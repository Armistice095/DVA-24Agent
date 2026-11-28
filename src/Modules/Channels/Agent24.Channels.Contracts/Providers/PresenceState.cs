namespace Agent24.Channels.Contracts.Providers;

/// <summary>Présence simulée auprès du client pendant le traitement (voir <c>01-architecture.md</c> §8.7).</summary>
public enum PresenceState
{
    /// <summary>« En train d'écrire… ». Expire vite côté canal : à renouveler (<c>ProviderCapabilities.TypingRefreshInterval</c>).</summary>
    Composing = 1,

    /// <summary>Fin de la saisie : à l'envoi, en cas d'erreur ou d'annulation.</summary>
    Paused = 2,
}
