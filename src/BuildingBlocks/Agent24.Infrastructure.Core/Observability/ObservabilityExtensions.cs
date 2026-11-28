using Agent24.Application.Abstractions.Tenancy;
using Agent24.Infrastructure.Core.Integration.Inbox;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Events;

namespace Agent24.Infrastructure.Core.Observability;

/// <summary>
/// Observabilité commune à tous les hôtes (API, Worker, Scheduler) : logs Serilog structurés vers la console et Seq,
/// traces OpenTelemetry (ASP.NET Core, HTTP sortant, PostgreSQL, messagerie) exportées en OTLP.
/// </summary>
public static class ObservabilityExtensions
{
    private const string ConsoleTemplate =
        "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}";

    /// <summary>À appeler en tout début de configuration de l'hôte, avant les autres services.</summary>
    public static TBuilder AddAgent24Observability<TBuilder>(this TBuilder builder, string serviceName)
        where TBuilder : IHostApplicationBuilder
    {
        var options = builder.Configuration.GetSection(ObservabilityOptions.SectionName).Get<ObservabilityOptions>()
            ?? new ObservabilityOptions();

        builder.Services.AddSerilog((_, logger) =>
        {
            logger
                .MinimumLevel.Information()
                .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
                .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information)
                .MinimumLevel.Override("System.Net.Http.HttpClient", LogEventLevel.Warning)
                .Enrich.FromLogContext()
                .Enrich.WithProperty("Service", serviceName)
                .Enrich.WithProperty("Environment", builder.Environment.EnvironmentName)
                // Après les valeurs par défaut : la section « Serilog » de la configuration peut les ajuster.
                .ReadFrom.Configuration(builder.Configuration)
                .WriteTo.Console(outputTemplate: ConsoleTemplate);

            if (!string.IsNullOrWhiteSpace(options.SeqUrl))
            {
                logger.WriteTo.Seq(options.SeqUrl, apiKey: options.SeqApiKey);
            }
        });

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource
                .AddService(
                    serviceName,
                    serviceNamespace: "24agent",
                    serviceVersion: typeof(ObservabilityExtensions).Assembly.GetName().Version?.ToString())
                .AddAttributes([new KeyValuePair<string, object>("deployment.environment.name", builder.Environment.EnvironmentName)]))
            .WithTracing(tracing =>
            {
                tracing.SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(options.TraceSampleRatio)));

                tracing
                    .AddAspNetCoreInstrumentation(aspNet =>
                        aspNet.Filter = context => !context.Request.Path.StartsWithSegments("/health"))
                    .AddHttpClientInstrumentation()
                    // Source native du pilote PostgreSQL : trace chaque commande SQL, y compris celles d'EF Core.
                    .AddSource("Npgsql")
                    // Consommation des messages (voir MessageProcessor).
                    .AddSource(MessageProcessor.ActivitySource.Name);

                if (!string.IsNullOrWhiteSpace(options.OtlpTracesEndpoint))
                {
                    tracing.AddOtlpExporter(otlp =>
                    {
                        otlp.Endpoint = new Uri(options.OtlpTracesEndpoint);
                        otlp.Protocol = OtlpExportProtocol.HttpProtobuf;

                        if (!string.IsNullOrWhiteSpace(options.SeqApiKey))
                        {
                            otlp.Headers = $"X-Seq-ApiKey={options.SeqApiKey}";
                        }
                    });
                }
            });

        return builder;
    }

    /// <summary>
    /// Une ligne de log par requête HTTP (méthode, chemin, statut, durée) avec TenantId et CorrelationId.
    /// À placer en premier dans le pipeline. Les appels /health sont enregistrés au niveau le plus bas.
    /// </summary>
    public static IApplicationBuilder UseAgent24RequestLogging(this IApplicationBuilder app) =>
        app.UseSerilogRequestLogging(options =>
        {
            options.GetLevel = (context, _, exception) =>
                exception is not null || context.Response.StatusCode >= 500
                    ? LogEventLevel.Error
                    : context.Request.Path.StartsWithSegments("/health")
                        ? LogEventLevel.Verbose
                        : LogEventLevel.Information;

            options.EnrichDiagnosticContext = (diagnostics, context) =>
            {
                if (context.RequestServices.GetService<ITenantContext>()?.TenantId is { } tenantId)
                {
                    diagnostics.Set("TenantId", tenantId);
                }

                diagnostics.Set("CorrelationId", RequestLogContextMiddleware.CorrelationIdOf(context));
            };
        });

    /// <summary>Ajoute TenantId, CorrelationId et UserId à tous les logs de la requête. À placer après <c>UseTenantResolution</c>.</summary>
    public static IApplicationBuilder UseRequestLogContext(this IApplicationBuilder app) =>
        app.UseMiddleware<RequestLogContextMiddleware>();
}
