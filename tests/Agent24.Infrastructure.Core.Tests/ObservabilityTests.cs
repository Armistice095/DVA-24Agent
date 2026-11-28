using System.Text.Json;
using Agent24.Infrastructure.Core.Integration.RabbitMq;
using Agent24.Infrastructure.Core.Observability;
using Agent24.Infrastructure.Core.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Agent24.Infrastructure.Core.Tests;

/// <summary>M0.7.1 : health checks et contexte de log. Seul le test « base joignable » exige PostgreSQL (docker compose up).</summary>
public class ObservabilityTests
{
    private static readonly string PostgresConnection =
        Environment.GetEnvironmentVariable("AGENT24_TEST_ADMIN_CONNECTION")
        ?? "Host=localhost;Port=5432;Username=agent24;Password=agent24_dev_password;Database=postgres";

    private static PostgresHealthCheck PostgresCheck(string? connectionString)
    {
        var settings = new Dictionary<string, string?>();
        if (connectionString is not null)
        {
            settings["ConnectionStrings:Agent24Db"] = connectionString;
        }

        return new PostgresHealthCheck(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
    }

    [Fact]
    public async Task Postgres_est_sain_quand_la_base_repond()
    {
        var result = await PostgresCheck(PostgresConnection).CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Healthy, result.Status);
    }

    [Fact]
    public async Task Postgres_est_defaillant_sans_chaine_de_connexion()
    {
        var result = await PostgresCheck(null).CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }

    [Fact]
    public async Task Postgres_est_defaillant_quand_la_base_est_injoignable()
    {
        var result = await PostgresCheck("Host=127.0.0.1;Port=1;Username=x;Password=x;Database=x;Timeout=2")
            .CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }

    [Fact]
    public async Task RabbitMq_est_defaillant_quand_le_broker_est_injoignable()
    {
        var check = new RabbitMqHealthCheck(Options.Create(new RabbitMqOptions
        {
            Host = "127.0.0.1",
            Port = 1,
            Username = "x",
            Password = "x",
        }));

        var result = await check.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }

    [Fact]
    public async Task La_reponse_de_sante_ne_revele_aucun_detail_d_exception()
    {
        var entries = new Dictionary<string, HealthReportEntry>
        {
            ["postgres"] = new(
                HealthStatus.Unhealthy,
                "PostgreSQL injoignable.",
                TimeSpan.FromMilliseconds(12),
                new InvalidOperationException("Password=secret-a-ne-pas-divulguer"),
                null),
        };
        var report = new HealthReport(entries, TimeSpan.FromMilliseconds(15));

        var context = new DefaultHttpContext { RequestServices = new ServiceCollection().BuildServiceProvider() };
        context.Response.Body = new MemoryStream();

        await HealthResponseWriter.WriteAsync(context, report);

        context.Response.Body.Position = 0;
        var json = await new StreamReader(context.Response.Body).ReadToEndAsync();
        using var document = JsonDocument.Parse(json);

        Assert.Equal("Unhealthy", document.RootElement.GetProperty("status").GetString());
        Assert.Equal("postgres", document.RootElement.GetProperty("checks")[0].GetProperty("name").GetString());
        Assert.DoesNotContain("secret", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Les_logs_d_une_requete_portent_le_tenant_et_la_correlation()
    {
        var tenantId = Guid.NewGuid();
        var tenant = new TenantContext();
        tenant.SetTenant(tenantId);
        var logger = new ScopeCapturingLogger<RequestLogContextMiddleware>();
        var context = new DefaultHttpContext();
        var nextWasCalled = false;

        var middleware = new RequestLogContextMiddleware(
            _ =>
            {
                nextWasCalled = true;
                return Task.CompletedTask;
            },
            logger);

        await middleware.InvokeAsync(context, tenant);

        var scope = Assert.IsType<Dictionary<string, object>>(Assert.Single(logger.Scopes));
        Assert.True(nextWasCalled);
        Assert.Equal(tenantId, scope["TenantId"]);
        Assert.False(string.IsNullOrWhiteSpace((string)scope["CorrelationId"]));
    }

    [Fact]
    public async Task Sans_tenant_resolu_le_log_ne_porte_pas_de_TenantId()
    {
        var logger = new ScopeCapturingLogger<RequestLogContextMiddleware>();
        var middleware = new RequestLogContextMiddleware(_ => Task.CompletedTask, logger);

        await middleware.InvokeAsync(new DefaultHttpContext(), new TenantContext());

        var scope = Assert.IsType<Dictionary<string, object>>(Assert.Single(logger.Scopes));
        Assert.False(scope.ContainsKey("TenantId"));
        Assert.True(scope.ContainsKey("CorrelationId"));
    }

    private sealed class ScopeCapturingLogger<T> : ILogger<T>
    {
        public List<object?> Scopes { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            Scopes.Add(state);
            return NullScope.Instance;
        }

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
        }

        private sealed class NullScope : IDisposable
        {
            public static readonly NullScope Instance = new();

            public void Dispose()
            {
            }
        }
    }
}
