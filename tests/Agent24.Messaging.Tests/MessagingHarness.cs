using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using Agent24.Infrastructure.Core.Integration;
using Agent24.Infrastructure.Core.Integration.Inbox;
using Agent24.Infrastructure.Core.Integration.Outbox;
using Agent24.Infrastructure.Core.Integration.RabbitMq;
using Agent24.Infrastructure.Core.Persistence;
using Agent24.Infrastructure.Core.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using RabbitMQ.Client;

namespace Agent24.Messaging.Tests;

/// <summary>
/// Environnement jetable pour un test : une base PostgreSQL neuve et un préfixe RabbitMQ unique,
/// sur les services du docker-compose (ou ceux de la CI). Tout est supprimé à la fin.
/// </summary>
public sealed class MessagingHarness : IAsyncDisposable
{
    public const string ConsumerName = "test.create-widget";
    public const string MessageType = "test.widget-requested.v1";

    private const string AppPassword = "agent24_app_dev_password";
    private const string RelayPassword = "agent24_relay_dev_password";

    private static readonly string AdminConnectionString =
        Environment.GetEnvironmentVariable("AGENT24_TEST_ADMIN_CONNECTION")
        ?? "Host=localhost;Port=5432;Username=agent24;Password=agent24_dev_password;Database=postgres";

    private readonly string _databaseName = $"agent24_test_{Guid.NewGuid():N}";
    private readonly ConcurrentQueue<IAsyncDisposable> _disposables = new();
    private readonly List<IHostedService> _hostedServices = [];

    // Journal du harnais et des services testés : sans lui, les erreurs que le consommateur capture puis réessaie
    // sont invisibles et un échec se résume à « file introuvable ».
    private readonly ConcurrentQueue<string> _journal = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    private ServiceProvider? _services;
    private IConnection? _brokerConnection;
    private string _appConnectionString = string.Empty;
    private string _testAdminConnectionString = string.Empty;
    private string _relayConnectionString = string.Empty;

    private MessagingHarness()
    {
        Rabbit = new RabbitMqOptions
        {
            Host = Environment.GetEnvironmentVariable("AGENT24_TEST_RABBITMQ_HOST") ?? "localhost",
            Username = Environment.GetEnvironmentVariable("AGENT24_TEST_RABBITMQ_USER") ?? "agent24",
            Password = Environment.GetEnvironmentVariable("AGENT24_TEST_RABBITMQ_PASSWORD") ?? "agent24_dev_password",
            NamePrefix = $"test.{Guid.NewGuid():N}.",
            // Un message à la fois : l'ordre de traitement est alors prévisible dans les tests.
            PrefetchCount = 1,
            ConsumerConcurrency = 1,
            DeliveryLimit = 2,
            RetryMinDelay = TimeSpan.FromMilliseconds(100),
            RetryMaxDelay = TimeSpan.FromMilliseconds(500),
            ReconnectDelay = TimeSpan.FromMilliseconds(200),
        };
        Topology = new RabbitMqTopology(Rabbit);
    }

    public RabbitMqOptions Rabbit { get; }

    public RabbitMqTopology Topology { get; }

    public HandlerProbe Probe => Services.GetRequiredService<HandlerProbe>();

    public MessageProcessor Processor => Services.GetRequiredService<MessageProcessor>();

    public ConsumerRegistration Registration => Services.GetRequiredService<ConsumerRegistration>();

    private ServiceProvider Services => _services ?? throw new InvalidOperationException("Harnais non initialisé.");

    public static async Task<MessagingHarness> CreateAsync()
    {
        var harness = new MessagingHarness();
        try
        {
            await harness.InitializeAsync();
        }
        catch
        {
            await harness.DisposeAsync();
            throw;
        }

        return harness;
    }

    public static async Task EventuallyAsync(Func<Task<bool>> condition, string expectation, TimeSpan? timeout = null)
    {
        var limit = timeout ?? TimeSpan.FromSeconds(30);
        var stopwatch = Stopwatch.StartNew();
        Exception? lastError = null;

        while (stopwatch.Elapsed < limit)
        {
            try
            {
                if (await condition())
                {
                    return;
                }
            }
            catch (Exception ex)
            {
                lastError = ex;
            }

            await Task.Delay(100);
        }

        Assert.Fail($"Attendu en moins de {limit.TotalSeconds:F0} s : {expectation}. {lastError?.Message}");
    }

    public RabbitMqPublisher CreatePublisher(RabbitMqOptions? options = null)
    {
        var publisher = new RabbitMqPublisher(
            Options.Create(options ?? Rabbit),
            Services.GetServices<ConsumerRegistration>());
        _disposables.Enqueue(publisher);
        return publisher;
    }

    public OutboxRelay CreateRelay(IMessagePublisher publisher, int batchSize = 50)
    {
        var relay = new OutboxRelay(
            publisher,
            Options.Create(new OutboxRelayOptions
            {
                ConnectionString = _relayConnectionString,
                BatchSize = batchSize,
                RetryBaseDelay = TimeSpan.FromMilliseconds(100),
            }),
            Services.GetServices<OutboxSource>(),
            NullLogger<OutboxRelay>.Instance);
        _disposables.Enqueue(relay);
        return relay;
    }

    /// <summary>Démarre les consommateurs et attend qu'ils soient abonnés.</summary>
    public async Task StartConsumersAsync()
    {
        foreach (var service in Services.GetServices<IHostedService>())
        {
            await service.StartAsync(CancellationToken.None);
            _hostedServices.Add(service);
        }

        try
        {
            await EventuallyAsync(
                async () =>
                {
                    await using var channel = await OpenChannelAsync();
                    return await channel.ConsumerCountAsync(Topology.QueueOf(ConsumerName)) == 1;
                },
                "un consommateur abonné",
                // La première déclaration d'une file quorum peut prendre ~25 s sur un broker lent (cluster_not_formed),
                // après quoi le consommateur réessaie : on laisse le temps à ce second essai.
                TimeSpan.FromSeconds(90));
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"{ex.Message}{Environment.NewLine}Journal du harnais :{Environment.NewLine}{string.Join(Environment.NewLine, _journal)}",
                ex);
        }
    }

    /// <summary>Exécute une action comme le ferait l'application, dans une portée liée à un tenant.</summary>
    public async Task InTenantScopeAsync(Guid tenantId, Func<TestModuleDbContext, Task> action)
    {
        await using var scope = Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetTenant(tenantId);
        await action(scope.ServiceProvider.GetRequiredService<TestModuleDbContext>());
    }

    public async Task<Guid> PublishThroughOutboxAsync(Guid tenantId, string name)
    {
        var message = new WidgetRequested(name);

        await InTenantScopeAsync(tenantId, async db =>
        {
            db.Publish(message);
            await db.SaveChangesAsync();
        });

        return message.MessageId;
    }

    public static MessageEnvelope Envelope(Guid tenantId, string name)
    {
        var message = new WidgetRequested(name);

        return new MessageEnvelope(
            message.MessageId,
            tenantId,
            MessageType,
            JsonSerializer.SerializeToUtf8Bytes(message, MessageContract.SerializerOptions),
            Guid.NewGuid().ToString("N"),
            null);
    }

    public Task<long> CountWidgetsAsync(string name) =>
        ScalarAsync("SELECT count(*) FROM test.widgets WHERE name = @value", name);

    public Task<long> CountWidgetsAsync(string name, Guid tenantId) =>
        ScalarAsync(
            "SELECT count(*) FROM test.widgets WHERE name = @value AND tenant_id = @tenant",
            name,
            tenantId);

    /// <summary>Requête de contrôle avec le compte administrateur (non soumis à la RLS).</summary>
    public async Task<long> ScalarAsync(string sql, object? value = null, Guid? tenantId = null)
    {
        await using var connection = new NpgsqlConnection(_testAdminConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        if (value is not null)
        {
            command.Parameters.AddWithValue("value", value);
        }

        if (tenantId is { } tenant)
        {
            command.Parameters.AddWithValue("tenant", tenant);
        }

        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    /// <summary>Coupe brutalement les connexions du relais, comme lors d'un arrêt du processus.</summary>
    public async Task KillRelayConnectionsAsync()
    {
        const string filter = "datname = current_database() AND usename = 'agent24_relay'";

        await ScalarAsync($"SELECT count(pg_terminate_backend(pid)) FROM pg_stat_activity WHERE {filter}");
        await EventuallyAsync(
            async () => await ScalarAsync($"SELECT count(*) FROM pg_stat_activity WHERE {filter}") == 0,
            "connexions du relais fermées");
    }

    public async Task<IChannel> OpenChannelAsync()
    {
        _brokerConnection ??= await new ConnectionFactory
        {
            HostName = Rabbit.Host,
            Port = Rabbit.Port,
            UserName = Rabbit.Username,
            Password = Rabbit.Password,
        }.CreateConnectionAsync();

        return await _brokerConnection.CreateChannelAsync();
    }

    public async Task<uint> MessageCountAsync(string queue)
    {
        await using var channel = await OpenChannelAsync();
        return await channel.MessageCountAsync(queue);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var service in _hostedServices)
        {
            await service.StopAsync(CancellationToken.None);
        }

        foreach (var disposable in _disposables)
        {
            await disposable.DisposeAsync();
        }

        if (_services is not null)
        {
            await DeleteTopologyAsync();
            await _services.DisposeAsync();
        }

        if (_brokerConnection is not null)
        {
            await _brokerConnection.DisposeAsync();
        }

        if (_appConnectionString.Length > 0)
        {
            await using var pooled = new NpgsqlConnection(_appConnectionString);
            NpgsqlConnection.ClearPool(pooled);
        }

        await using var admin = new NpgsqlConnection(AdminConnectionString);
        await admin.OpenAsync();
        await ExecuteAsync(admin, $"DROP DATABASE IF EXISTS \"{_databaseName}\" WITH (FORCE)");
    }

    private async Task InitializeAsync()
    {
        try
        {
            await using var admin = new NpgsqlConnection(AdminConnectionString);
            await admin.OpenAsync();
            await ExecuteAsync(admin, CreateRoleSql(TenantRowLevelSecurity.AppRole, AppPassword));
            await ExecuteAsync(admin, CreateRoleSql(MessagingSchema.RelayRole, RelayPassword));
            await ExecuteAsync(admin, $"CREATE DATABASE \"{_databaseName}\"");
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "PostgreSQL est inaccessible. Lancer l'infrastructure (cd deploy/dev puis docker compose up -d) " +
                "ou définir AGENT24_TEST_ADMIN_CONNECTION. Détail : " + ex.Message, ex);
        }

        _testAdminConnectionString = ConnectionStringFor(null, null);
        _appConnectionString = ConnectionStringFor(TenantRowLevelSecurity.AppRole, AppPassword);
        _relayConnectionString = ConnectionStringFor(MessagingSchema.RelayRole, RelayPassword);

        await using (var db = new NpgsqlConnection(_testAdminConnectionString))
        {
            await db.OpenAsync();
            await ExecuteAsync(db, MessagingSchema.Script("test"));
            await ExecuteAsync(db, "CREATE TABLE test.widgets (id uuid PRIMARY KEY, tenant_id uuid NOT NULL, name text NOT NULL)");
            await ExecuteAsync(db, TenantRowLevelSecurity.Script("test", "widgets"));
        }

        _journal.Enqueue($"[+{_clock.Elapsed.TotalSeconds:F1}s] Base de test créée et schéma appliqué.");

        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddProvider(new JournalLoggerProvider(_journal, _clock)));
        services.AddMultiTenancy();
        services.AddIntegrationMessaging();
        services.AddSingleton<HandlerProbe>();
        services.AddDbContext<TestModuleDbContext>((sp, options) =>
            options.UseNpgsql(_appConnectionString).AddTenantInterceptors(sp));
        services.AddOutboxSource("test");
        services.AddIntegrationConsumer<WidgetRequested, CreateWidgetHandler, TestModuleDbContext>(ConsumerName);
        services.AddRabbitMqConsumers(new ConfigurationBuilder().Build());
        services.Configure<RabbitMqOptions>(options =>
        {
            options.Host = Rabbit.Host;
            options.Username = Rabbit.Username;
            options.Password = Rabbit.Password;
            options.NamePrefix = Rabbit.NamePrefix;
            options.PrefetchCount = Rabbit.PrefetchCount;
            options.ConsumerConcurrency = Rabbit.ConsumerConcurrency;
            options.DeliveryLimit = Rabbit.DeliveryLimit;
            options.RetryMinDelay = Rabbit.RetryMinDelay;
            options.RetryMaxDelay = Rabbit.RetryMaxDelay;
            options.ReconnectDelay = Rabbit.ReconnectDelay;
        });

        _services = services.BuildServiceProvider(validateScopes: true);
    }

    private async Task DeleteTopologyAsync()
    {
        try
        {
            await using var channel = await OpenChannelAsync();
            string[] queues =
            [
                Topology.QueueOf(ConsumerName),
                Topology.DeadLetterQueueOf(ConsumerName),
                Topology.UnroutedQueue,
            ];

            foreach (var queue in queues)
            {
                await channel.QueueDeleteAsync(queue, ifUnused: false, ifEmpty: false);
            }

            foreach (var exchange in new[] { Topology.EventsExchange, Topology.DeadLetterExchange, Topology.UnroutedExchange })
            {
                await channel.ExchangeDeleteAsync(exchange);
            }
        }
        catch (Exception)
        {
            // Nettoyage « au mieux » : un test sans broker ne doit pas échouer ici.
        }
    }

    private string ConnectionStringFor(string? username, string? password)
    {
        var builder = new NpgsqlConnectionStringBuilder(AdminConnectionString) { Database = _databaseName };
        if (username is not null)
        {
            builder.Username = username;
            builder.Password = password;
        }

        return builder.ConnectionString;
    }

    private static string CreateRoleSql(string role, string password) =>
        $"DO $$ BEGIN IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = '{role}') THEN " +
        $"CREATE ROLE {role} LOGIN PASSWORD '{password}' NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS; " +
        "END IF; EXCEPTION WHEN duplicate_object OR unique_violation THEN NULL; END $$;";

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private sealed class JournalLoggerProvider(ConcurrentQueue<string> journal, Stopwatch clock) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new JournalLogger(categoryName, journal, clock);

        public void Dispose()
        {
        }

        private sealed class JournalLogger(string category, ConcurrentQueue<string> journal, Stopwatch clock) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (!IsEnabled(logLevel))
                {
                    return;
                }

                var detail = exception is null ? string.Empty : $" | {exception.GetType().Name}: {exception.Message}";
                journal.Enqueue($"[+{clock.Elapsed.TotalSeconds:F1}s] {logLevel} {category}: {formatter(state, exception)}{detail}");
            }
        }
    }
}
