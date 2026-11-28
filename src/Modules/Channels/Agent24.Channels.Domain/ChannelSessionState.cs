namespace Agent24.Channels.Domain;

/// <summary>
/// État de la session d'une connexion auprès du fournisseur (couplage WhatsApp, validité du jeton…).
/// Les valeurs numériques sont stockées en base : ne jamais les renuméroter.
/// </summary>
public enum ChannelSessionState
{
    /// <summary>Connexion créée, jamais couplée au fournisseur.</summary>
    Pending = 0,

    /// <summary>Session active : le canal peut recevoir et envoyer.</summary>
    Connected = 1,

    /// <summary>Session perdue (déconnexion, jeton révoqué) : un nouveau couplage est nécessaire.</summary>
    Disconnected = 2,
}
