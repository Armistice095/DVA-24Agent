using Agent24.Application.Abstractions.Messaging;
using Agent24.Application.Abstractions.Tenancy;

namespace Agent24.Infrastructure.Core.Messaging;

/// <summary>
/// Garde de pipeline : vérifie qu'un tenant est résolu avant d'exécuter le handler.
/// Sans tenant, l'exécution est refusée (échec fermé) pour éviter toute fuite inter-tenant.
/// </summary>
internal sealed class TenantResolutionBehavior<TRequest, TResponse>(ITenantContext tenantContext)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async ValueTask<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (!tenantContext.IsResolved)
        {
            throw new InvalidOperationException(
                "Aucun tenant n'est résolu pour l'opération en cours : exécution refusée.");
        }

        return await next();
    }
}
