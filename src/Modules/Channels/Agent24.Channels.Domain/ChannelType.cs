namespace Agent24.Channels.Domain;

/// <summary>
/// Type de canal d'une connexion. Les valeurs numériques sont stockées en base : ne jamais les renuméroter.
/// </summary>
public enum ChannelType
{
    /// <summary>WhatsApp via une instance Wuzapi (développement et recette, D-001).</summary>
    WhatsAppWuzapi = 1,

    /// <summary>WhatsApp Business Cloud API de Meta (production, D-001).</summary>
    WhatsAppCloud = 2,

    Messenger = 3,

    Email = 4,
}
