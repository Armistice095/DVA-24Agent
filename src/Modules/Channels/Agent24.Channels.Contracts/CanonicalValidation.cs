namespace Agent24.Channels.Contracts;

/// <summary>Contrôles partagés par les messages canoniques et les capacités de canal.</summary>
internal static class CanonicalValidation
{
    /// <summary>Identifiant fourni par un canal (message, contact, destinataire) : renseigné et borné.</summary>
    public static bool IsIdentifier(string? value, int maxLength) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= maxLength;

    /// <summary>Retire les paramètres d'un type MIME (« audio/ogg; codecs=opus » devient « audio/ogg »).</summary>
    public static string NormalizeMimeType(string mimeType)
    {
        var semicolon = mimeType.IndexOf(';');
        return (semicolon >= 0 ? mimeType[..semicolon] : mimeType).Trim();
    }

    /// <summary>Forme « type/sous-type », paramètres éventuels ignorés.</summary>
    public static bool IsMimeType(string? mimeType, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(mimeType) || mimeType.Length > maxLength)
        {
            return false;
        }

        var bare = NormalizeMimeType(mimeType);
        var slash = bare.IndexOf('/');

        return slash > 0
            && slash < bare.Length - 1
            && bare.IndexOf('/', slash + 1) < 0
            && !bare.Any(char.IsWhiteSpace);
    }

    public static bool IsHttpUrl(Uri? uri, bool httpsOnly) =>
        uri is { IsAbsoluteUri: true }
        && (uri.Scheme == Uri.UriSchemeHttps || (!httpsOnly && uri.Scheme == Uri.UriSchemeHttp));

    /// <summary>Horodatage renseigné et exprimé en UTC (décalage nul).</summary>
    public static bool IsUtcTimestamp(DateTimeOffset value) =>
        value != default && value.Offset == TimeSpan.Zero;
}
