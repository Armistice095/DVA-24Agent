using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Agent24.Infrastructure.Core.Tenancy;

/// <summary>
/// Résout le tenant d'une requête HTTP à partir de la claim « tenant_id » du jeton authentifié.
/// Le tenant ne vient JAMAIS d'un en-tête, d'une route ou d'un paramètre fournis par le client.
/// </summary>
public sealed class TenantResolutionMiddleware(RequestDelegate next)
{
    public const string ClaimType = "tenant_id";

    public async Task InvokeAsync(HttpContext context, TenantContext tenantContext)
    {
        var claimValue = context.User.FindFirst(ClaimType)?.Value;

        if (Guid.TryParse(claimValue, out var tenantId) && tenantId != Guid.Empty)
        {
            tenantContext.SetTenant(tenantId);
        }

        await next(context);
    }
}

public static class TenantResolutionExtensions
{
    /// <summary>À placer après l'authentification.</summary>
    public static IApplicationBuilder UseTenantResolution(this IApplicationBuilder app) =>
        app.UseMiddleware<TenantResolutionMiddleware>();
}
