using Agent24.Infrastructure.Core.Integration.RabbitMq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Agent24.Infrastructure.Core.Observability;

/// <summary>PostgreSQL répond-il à une requête simple avec la chaîne de connexion de l'application ?</summary>
public sealed class PostgresHealthCheck(IConfiguration configuration) : IHealthCheck
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var connectionString = configuration.GetConnectionString("Agent24Db");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return HealthCheckResult.Unhealthy("Chaîne de connexion 'Agent24Db' absente.");
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);

        try
        {
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync(timeout.Token);
            await using var command = new NpgsqlCommand("SELECT 1", connection);
            await command.ExecuteScalarAsync(timeout.Token);
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("PostgreSQL injoignable.", ex);
        }
    }
}

/// <summary>RabbitMQ accepte-t-il une connexion avec les identifiants de l'application ?</summary>
public sealed class RabbitMqHealthCheck(IOptions<RabbitMqOptions> options) : IHealthCheck
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);

        try
        {
            var factory = options.Value.CreateConnectionFactory("agent24-health");
            await using var connection = await factory.CreateConnectionAsync(timeout.Token);
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("RabbitMQ injoignable.", ex);
        }
    }
}

/// <summary>Sans point d'accès HTTP (Worker, Scheduler) : écrit l'état de santé dans les logs, donc dans Seq.</summary>
public sealed class LogHealthCheckPublisher(ILogger<LogHealthCheckPublisher> logger) : IHealthCheckPublisher
{
    private HealthStatus _previous = HealthStatus.Healthy;

    public Task PublishAsync(HealthReport report, CancellationToken cancellationToken)
    {
        if (report.Status == HealthStatus.Healthy)
        {
            if (_previous == HealthStatus.Healthy)
            {
                logger.LogDebug("Santé : toutes les vérifications sont au vert.");
            }
            else
            {
                logger.LogInformation("Santé rétablie : toutes les vérifications sont au vert.");
            }
        }
        else
        {
            foreach (var (name, entry) in report.Entries.Where(e => e.Value.Status != HealthStatus.Healthy))
            {
                logger.LogWarning(entry.Exception, "Vérification de santé en échec : {Check} ({Status}) {Description}", name, entry.Status, entry.Description);
            }
        }

        _previous = report.Status;
        return Task.CompletedTask;
    }
}

/// <summary>Réponse JSON de /health/ready : nom, statut et durée de chaque vérification, jamais le détail des exceptions.</summary>
public static class HealthResponseWriter
{
    public static Task WriteAsync(HttpContext context, HealthReport report) =>
        context.Response.WriteAsJsonAsync(new
        {
            status = report.Status.ToString(),
            totalMs = (int)report.TotalDuration.TotalMilliseconds,
            checks = report.Entries.Select(entry => new
            {
                name = entry.Key,
                status = entry.Value.Status.ToString(),
                ms = (int)entry.Value.Duration.TotalMilliseconds,
            }),
        });
}

public static class HealthCheckExtensions
{
    /// <summary>Étiquette des vérifications qui conditionnent la disponibilité du service.</summary>
    public const string ReadyTag = "ready";

    /// <summary>
    /// Enregistre les vérifications. <paramref name="includeBroker"/> : le service dépend de RabbitMQ (Worker).
    /// <paramref name="logResults"/> : publie l'état dans les logs toutes les 30 s (hôtes sans HTTP).
    /// </summary>
    public static IServiceCollection AddAgent24HealthChecks(
        this IServiceCollection services,
        bool includeBroker = false,
        bool logResults = false)
    {
        var checks = services.AddHealthChecks()
            .AddCheck<PostgresHealthCheck>("postgres", failureStatus: null, tags: [ReadyTag]);

        if (includeBroker)
        {
            checks.AddCheck<RabbitMqHealthCheck>("rabbitmq", failureStatus: null, tags: [ReadyTag]);
        }

        if (logResults)
        {
            services.Configure<HealthCheckPublisherOptions>(options =>
            {
                options.Delay = TimeSpan.FromSeconds(10);
                options.Period = TimeSpan.FromSeconds(30);
                options.Predicate = registration => registration.Tags.Contains(ReadyTag);
            });
            services.AddSingleton<IHealthCheckPublisher, LogHealthCheckPublisher>();
        }

        return services;
    }

    /// <summary>
    /// /health/live : le processus répond (aucune dépendance vérifiée : un redémarrage ne réparerait pas la base).
    /// /health/ready : les dépendances répondent ; 503 sinon.
    /// </summary>
    public static IEndpointRouteBuilder MapAgent24HealthChecks(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        endpoints.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains(ReadyTag),
            ResponseWriter = HealthResponseWriter.WriteAsync,
        });

        return endpoints;
    }
}
