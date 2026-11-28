namespace Agent24.Infrastructure.Core.Integration.Outbox;

public sealed class OutboxRelayOptions
{
    public const string SectionName = "Outbox";

    /// <summary>Connexion PostgreSQL avec le rôle agent24_relay (jamais le rôle applicatif).</summary>
    public string ConnectionString { get; set; } = string.Empty;

    public TimeSpan PollingInterval { get; set; } = TimeSpan.FromMilliseconds(500);

    public int BatchSize { get; set; } = 50;

    /// <summary>Délai après le premier échec ; il double à chaque tentative.</summary>
    public TimeSpan RetryBaseDelay { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>Plafond du délai. Le relais n'abandonne jamais un message.</summary>
    public TimeSpan RetryMaxDelay { get; set; } = TimeSpan.FromMinutes(5);

    public TimeSpan CleanupInterval { get; set; } = TimeSpan.FromHours(1);

    public TimeSpan ProcessedOutboxRetention { get; set; } = TimeSpan.FromDays(7);

    /// <summary>Durée pendant laquelle un doublon est reconnu.</summary>
    public TimeSpan InboxRetention { get; set; } = TimeSpan.FromDays(30);
}
