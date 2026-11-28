namespace Agent24.Application.Abstractions.Messaging;

/// <summary>
/// Unité de travail d'un module : enveloppe le DbContext du module dans une transaction.
/// Chaque module enregistre sa propre implémentation (ex. autour de son ModuleDbContext).
/// Le <see cref="TransactionBehavior{TRequest,TResponse}"/> en commence et commit/rollback
/// toutes les unités de travail enregistrées autour de l'exécution d'un handler.
/// </summary>
public interface IUnitOfWork : IDisposable
{
    /// <summary>Démarre une transaction sur le DbContext du module.</summary>
    Task BeginTransactionAsync(CancellationToken cancellationToken = default);

    /// <summary>Valide la transaction et persiste les modifications.</summary>
    Task CommitTransactionAsync(CancellationToken cancellationToken = default);

    /// <summary>Annule la transaction et rejette les modifications.</summary>
    Task RollbackTransactionAsync(CancellationToken cancellationToken = default);
}
