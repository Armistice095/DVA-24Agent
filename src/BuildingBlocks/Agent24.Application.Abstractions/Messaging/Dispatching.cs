namespace Agent24.Application.Abstractions.Messaging;

/// <summary>Point d'entrée unique pour exécuter une commande ou une requête.</summary>
public interface ISender
{
    ValueTask<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default);
}

public delegate ValueTask<TResponse> RequestHandlerDelegate<TResponse>();

/// <summary>Étape du pipeline entourant l'exécution d'un handler (validation, journalisation, transaction…).</summary>
public interface IPipelineBehavior<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    ValueTask<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken);
}
