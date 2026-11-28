using Agent24.Application.Abstractions.Messaging;

namespace Agent24.Infrastructure.Core.Messaging;

/// <summary>
/// Enveloppe l'exécution du handler dans une transaction sur toutes les unités de travail
/// enregistrées (une par module via son DbContext). En cas d'exception, tout est rollbacké.
/// </summary>
internal sealed class TransactionBehavior<TRequest, TResponse>(
    IEnumerable<IUnitOfWork> unitOfWorks)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly IUnitOfWork[] _unitOfWorks = unitOfWorks.ToArray();

    public async ValueTask<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (_unitOfWorks.Length == 0)
        {
            return await next();
        }

        foreach (var uow in _unitOfWorks)
        {
            await uow.BeginTransactionAsync(cancellationToken);
        }

        try
        {
            var response = await next();

            foreach (var uow in _unitOfWorks)
            {
                await uow.CommitTransactionAsync(cancellationToken);
            }

            return response;
        }
        catch
        {
            foreach (var uow in _unitOfWorks)
            {
                await uow.RollbackTransactionAsync(cancellationToken);
            }

            throw;
        }
    }
}
