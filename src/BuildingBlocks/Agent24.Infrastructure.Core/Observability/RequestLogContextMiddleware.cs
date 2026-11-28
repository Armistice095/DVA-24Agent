using System.Diagnostics;
using Agent24.Application.Abstractions.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Agent24.Infrastructure.Core.Observability;

/// <summary>
/// Rend chaque log écrit pendant une requête retrouvable : CorrelationId (identifiant de trace, le même que celui
/// des messages publiés par la requête), TenantId et UserId. Renvoie aussi le CorrelationId au client
/// (en-tête <c>X-Correlation-Id</c>) pour qu'un support puisse retrouver la requête dans Seq.
/// </summary>
public sealed class RequestLogContextMiddleware(RequestDelegate next, ILogger<RequestLogContextMiddleware> logger)
{
    public const string CorrelationHeader = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext context, ITenantContext tenantContext)
    {
        var correlationId = CorrelationIdOf(context);
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[CorrelationHeader] = correlationId;
            return Task.CompletedTask;
        });

        var properties = new Dictionary<string, object> { ["CorrelationId"] = correlationId };

        if (tenantContext.TenantId is { } tenantId)
        {
            properties["TenantId"] = tenantId;
        }

        if (context.User.FindFirst("sub")?.Value is { Length: > 0 } userId)
        {
            properties["UserId"] = userId;
        }

        using (logger.BeginScope(properties))
        {
            await next(context);
        }
    }

    /// <summary>Identifiant de la trace W3C en cours (comme <c>MessageContext</c>), sinon celui du serveur web.</summary>
    public static string CorrelationIdOf(HttpContext context) =>
        Activity.Current is { } activity ? activity.TraceId.ToHexString() : context.TraceIdentifier;
}
