using System.Diagnostics;

namespace Agent24.Infrastructure.Core.Integration;

/// <summary>
/// Corrélation de la portée courante : héritée du message en cours de traitement, sinon de la trace active.
/// Tous les messages publiés dans la même portée partagent la même valeur.
/// </summary>
public sealed class MessageContext
{
    public string? CorrelationId { get; private set; }

    public void SetCorrelationId(string correlationId) => CorrelationId = correlationId;

    public string GetOrCreateCorrelationId() =>
        CorrelationId ??= Activity.Current is { IdFormat: ActivityIdFormat.W3C } activity
            ? activity.TraceId.ToHexString()
            : Guid.NewGuid().ToString("N");
}
