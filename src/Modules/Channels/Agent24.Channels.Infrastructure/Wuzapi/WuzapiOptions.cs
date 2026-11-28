namespace Agent24.Channels.Infrastructure.Wuzapi;

/// <summary>
/// Réglages de l'adaptateur Wuzapi (section « Wuzapi »). Wuzapi est un fournisseur non officiel, réservé au
/// développement et à la démonstration interne (D-001) : l'adaptateur n'est enregistré que si <see cref="Enabled"/> est vrai,
/// ce qui n'est le cas que dans <c>appsettings.Development.json</c>.
/// </summary>
public sealed class WuzapiOptions
{
    public const string SectionName = "Wuzapi";

    /// <summary>Active l'adaptateur. Faux par défaut : jamais en production.</summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Adresse de l'instance Wuzapi, utilisée quand la connexion n'a pas de secret <c>baseUrl</c> (ex. http://localhost:8080).
    /// </summary>
    public string? BaseUrl { get; set; }

    /// <summary>Durée maximale d'une tentative HTTP vers Wuzapi.</summary>
    public TimeSpan AttemptTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>Durée maximale d'un appel, nouvelles tentatives comprises. Doit dépasser <see cref="AttemptTimeout"/>.</summary>
    public TimeSpan TotalTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Nouvelles tentatives après un échec passager (réseau, 408, 429, 5xx).</summary>
    public int MaxRetries { get; set; } = 2;

    /// <summary>Délai de base entre deux tentatives (exponentiel, avec gigue).</summary>
    public TimeSpan RetryBaseDelay { get; set; } = TimeSpan.FromMilliseconds(500);

    /// <summary>Taille maximale d'une image sortante (Wuzapi la reçoit en base64 dans le corps JSON).</summary>
    public long MaxImageBytes { get; set; } = 5 * 1024 * 1024;

    /// <summary>Taille maximale d'un document sortant (idem : base64 dans le corps JSON).</summary>
    public long MaxDocumentBytes { get; set; } = 16 * 1024 * 1024;

    /// <summary>Intervalle de renouvellement de « en train d'écrire » (la présence expire vite côté WhatsApp).</summary>
    public TimeSpan TypingRefreshInterval { get; set; } = TimeSpan.FromSeconds(10);
}
