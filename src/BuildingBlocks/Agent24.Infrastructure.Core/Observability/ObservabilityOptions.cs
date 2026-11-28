namespace Agent24.Infrastructure.Core.Observability;

/// <summary>
/// Réglages d'observabilité (section « Observability »). Toutes les destinations sont facultatives :
/// sans URL, les logs restent dans la console et aucune trace n'est exportée.
/// En production : variables d'environnement <c>Observability__SeqUrl</c>, <c>Observability__SeqApiKey</c>, etc.
/// </summary>
public sealed class ObservabilityOptions
{
    public const string SectionName = "Observability";

    /// <summary>Adresse de Seq pour les logs, par exemple http://localhost:5341.</summary>
    public string? SeqUrl { get; set; }

    /// <summary>Clé d'API Seq (logs et traces). Jamais dans un fichier versionné.</summary>
    public string? SeqApiKey { get; set; }

    /// <summary>
    /// Adresse OTLP/HTTP pour les traces, par exemple http://localhost:5341/ingest/otlp/v1/traces (Seq).
    /// Sans valeur, les traces sont créées (corrélation, ids dans les logs) mais pas exportées.
    /// </summary>
    public string? OtlpTracesEndpoint { get; set; }

    /// <summary>Part des traces conservées, de 0 à 1 (1 en développement ; à baisser si le volume l'exige).</summary>
    public double TraceSampleRatio { get; set; } = 1.0;
}
