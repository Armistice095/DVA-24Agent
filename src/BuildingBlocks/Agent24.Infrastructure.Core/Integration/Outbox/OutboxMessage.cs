using Agent24.SharedKernel;

namespace Agent24.Infrastructure.Core.Integration.Outbox;

/// <summary>
/// Ligne d'outbox telle que l'application l'écrit. L'état de publication (tentatives, date d'envoi)
/// appartient au relais et n'est pas mappé ici.
/// </summary>
public sealed class OutboxMessage : TenantEntity<Guid>
{
    private OutboxMessage()
    {
    }

    public OutboxMessage(
        Guid id,
        string type,
        string payload,
        DateTimeOffset occurredOn,
        string correlationId,
        string? traceParent)
        : base(id)
    {
        Type = type;
        Payload = payload;
        OccurredOn = occurredOn;
        CorrelationId = correlationId;
        TraceParent = traceParent;
    }

    public string Type { get; private set; } = string.Empty;

    public string Payload { get; private set; } = string.Empty;

    public DateTimeOffset OccurredOn { get; private set; }

    public string CorrelationId { get; private set; } = string.Empty;

    public string? TraceParent { get; private set; }
}
