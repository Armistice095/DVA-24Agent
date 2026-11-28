using Agent24.SharedKernel;

namespace Agent24.Application.Abstractions.Messaging;

/// <summary>Demande envoyée au dispatcher (commande ou requête).</summary>
public interface IRequest<out TResponse>
{
}

/// <summary>Commande sans valeur de retour.</summary>
public interface ICommand : IRequest<Result>
{
}

/// <summary>Commande avec valeur de retour.</summary>
public interface ICommand<TResponse> : IRequest<Result<TResponse>>
{
}

/// <summary>Requête en lecture seule.</summary>
public interface IQuery<TResponse> : IRequest<Result<TResponse>>
{
}
