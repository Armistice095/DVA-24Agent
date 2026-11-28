using Agent24.CompositionRoot;
using Agent24.Infrastructure.Core.Observability;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);

builder.AddAgent24Observability("agent24-worker");

builder.Services.AddAgent24Modules(builder.Configuration);
builder.Services.AddAgent24BackgroundMessaging(builder.Configuration);

// Pas de point d'accès HTTP : l'état de PostgreSQL et de RabbitMQ est écrit dans les logs toutes les 30 s.
builder.Services.AddAgent24HealthChecks(includeBroker: true, logResults: true);

using var host = builder.Build();
await host.RunAsync();
