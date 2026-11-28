using System.Globalization;
using System.Text;
using System.Text.Json;
using Agent24.Channels.Application.Providers;
using Agent24.Channels.Contracts.Messages;
using Microsoft.AspNetCore.WebUtilities;

namespace Agent24.Channels.Infrastructure.Wuzapi;

/// <summary>
/// Traduit un webhook Wuzapi en <see cref="InboundMessage"/>. Pur : aucune entrée-sortie, aucun secret.
/// </summary>
/// <remarks>
/// <para>
/// Wuzapi publie les événements de la bibliothèque whatsmeow : <c>{"type":"Message","event":{"Info":{…},"Message":{…}}}</c>.
/// Selon la version et <c>WEBHOOK_FORMAT</c>, ce JSON arrive soit comme corps (<c>json</c>), soit dans le champ de formulaire
/// <c>jsonData</c> (<c>form</c>) ; le lecteur accepte les deux, et un JSON dont la racine porte <c>jsonData</c>.
/// Les noms de propriétés sont lus sans tenir compte de la casse.
/// </para>
/// <para>
/// Tout ce qui n'est pas un message entrant individuel exploitable est ignoré (retour <c>null</c>) : événements autres que
/// <c>Message</c>, messages envoyés par nous (<c>IsFromMe</c>), groupes, statuts, diffusions, réactions, protocole.
/// </para>
/// </remarks>
internal static class WuzapiWebhookParser
{
    private const string UserServer = "s.whatsapp.net";

    private static readonly string[] Wrappers =
        ["ephemeralMessage", "viewOnceMessage", "viewOnceMessageV2", "documentWithCaptionMessage"];

    /// <summary>Contenus reçus mais non gérés en MVP : l'agent répond poliment qu'il ne les traite pas.</summary>
    private static readonly string[] UnsupportedContent =
    [
        "videoMessage", "stickerMessage", "locationMessage", "liveLocationMessage",
        "contactMessage", "contactsArrayMessage", "pollCreationMessage", "pollCreationMessageV2", "pollCreationMessageV3",
    ];

    /// <param name="ignoredReason">Motif de l'ignorance, sans donnée du client, pour les journaux de diagnostic.</param>
    public static InboundMessage? Parse(RawWebhook webhook, out string? ignoredReason)
    {
        ignoredReason = null;

        var payload = ExtractPayload(webhook);
        if (payload is null)
        {
            ignoredReason = "corps illisible";
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;

            // Certaines versions emballent l'événement dans une chaîne « jsonData », même en mode JSON.
            if (GetString(root, "jsonData") is { Length: > 0 } nested)
            {
                using var inner = JsonDocument.Parse(nested);
                return ParseEnvelope(inner.RootElement, webhook, out ignoredReason);
            }

            return ParseEnvelope(root, webhook, out ignoredReason);
        }
        catch (JsonException)
        {
            ignoredReason = "JSON invalide";
            return null;
        }
    }

    private static InboundMessage? ParseEnvelope(JsonElement envelope, RawWebhook webhook, out string? ignoredReason)
    {
        ignoredReason = null;

        if (!string.Equals(GetString(envelope, "type"), "Message", StringComparison.OrdinalIgnoreCase))
        {
            ignoredReason = "événement autre qu'un message";
            return null;
        }

        if (!TryGet(envelope, "event", out var evt)
            || !TryGet(evt, "Info", out var info)
            || !TryGet(evt, "Message", out var content))
        {
            ignoredReason = "événement sans Info ou sans Message";
            return null;
        }

        if (GetBool(info, "IsFromMe") || GetBool(info, "IsGroup"))
        {
            ignoredReason = "message envoyé par nous ou conversation de groupe";
            return null;
        }

        var chatPhone = PhoneFromJid(GetString(info, "Chat"), out var chatServer);
        if (chatServer is not null && chatServer != UserServer && !IsLid(chatServer))
        {
            ignoredReason = "conversation qui n'est pas individuelle (groupe, statut, diffusion)";
            return null;
        }

        var senderId = FirstUserPhone(GetString(info, "Sender"), GetString(info, "SenderAlt"), chatServer == UserServer ? chatPhone : null);
        if (senderId is null)
        {
            ignoredReason = "numéro de l'expéditeur introuvable (identifiant LID sans numéro associé ?)";
            return null;
        }

        var externalId = GetString(info, "ID");
        if (string.IsNullOrWhiteSpace(externalId))
        {
            ignoredReason = "message sans identifiant";
            return null;
        }

        var body = BuildContent(content, envelope);
        if (body is null)
        {
            ignoredReason = "contenu ignoré (réaction, protocole, type inconnu)";
            return null;
        }

        var message = new InboundMessage
        {
            ExternalMessageId = externalId,
            SenderId = senderId,
            SenderName = Truncate(GetString(info, "PushName"), InboundMessage.NameMaxLength),
            Type = body.Type,
            Text = body.Text,
            Media = body.Media,
            SentAt = ParseTimestamp(GetString(info, "Timestamp"), webhook.ReceivedAt),
            ReplyToExternalMessageId = body.ReplyTo,
        };

        var validation = message.Validate();
        if (validation.IsFailure)
        {
            ignoredReason = $"message invalide : {validation.Error.Message}";
            return null;
        }

        return message;
    }

    private sealed record Content(InboundMessageType Type, string? Text, InboundMedia? Media, string? ReplyTo);

    private static Content? BuildContent(JsonElement message, JsonElement envelope)
    {
        message = Unwrap(message);

        if (GetString(message, "conversation") is { Length: > 0 } plain)
        {
            return new Content(InboundMessageType.Text, plain, null, null);
        }

        if (TryGet(message, "extendedTextMessage", out var extended)
            && GetString(extended, "text") is { Length: > 0 } extendedText)
        {
            return new Content(InboundMessageType.Text, extendedText, null, ReplyTo(extended));
        }

        if (TryGet(message, "imageMessage", out var image))
        {
            return MediaContent(InboundMessageType.Image, image, envelope, "image/jpeg");
        }

        if (TryGet(message, "documentMessage", out var document))
        {
            return MediaContent(InboundMessageType.Document, document, envelope, "application/octet-stream");
        }

        if (TryGet(message, "audioMessage", out var audio))
        {
            return MediaContent(InboundMessageType.Audio, audio, envelope, "audio/ogg");
        }

        foreach (var name in UnsupportedContent)
        {
            if (TryGet(message, name, out _))
            {
                return new Content(InboundMessageType.Unsupported, null, null, null);
            }
        }

        return null;
    }

    private static Content? MediaContent(InboundMessageType type, JsonElement media, JsonElement envelope, string defaultMime)
    {
        // Media remise par Wuzapi dans l'enveloppe (stockage S3 configuré côté Wuzapi) : on la préfère au déchiffrement.
        Uri? s3Url = null;
        if (TryGet(envelope, "s3", out var s3)
            && Uri.TryCreate(GetString(s3, "url"), UriKind.Absolute, out var parsedS3)
            && (parsedS3.Scheme == Uri.UriSchemeHttps || parsedS3.Scheme == Uri.UriSchemeHttp))
        {
            s3Url = parsedS3;
        }

        var url = GetString(media, "URL");
        var directPath = GetString(media, "directPath");
        var mediaKey = GetString(media, "mediaKey");
        var mime = FirstNonBlank(GetString(media, "mimetype"), GetString(envelope, "mimeType")) ?? defaultMime;
        var length = GetLong(media, "fileLength");

        if (s3Url is null && string.IsNullOrWhiteSpace(url) && string.IsNullOrWhiteSpace(directPath))
        {
            return null;
        }

        // Poignée opaque lue par DownloadMediaAsync (M1.3.3) : les champs exigés par /chat/download*. Contient la clé de
        // déchiffrement du média : un secret, jamais journalisé.
        var handle = new Dictionary<string, object>();
        AddIfPresent(handle, "url", url);
        AddIfPresent(handle, "directPath", directPath);
        AddIfPresent(handle, "mediaKey", mediaKey);
        AddIfPresent(handle, "mimetype", mime);
        AddIfPresent(handle, "fileSha256", GetString(media, "fileSha256"));
        AddIfPresent(handle, "fileEncSha256", GetString(media, "fileEncSha256"));
        if (length is > 0)
        {
            handle["fileLength"] = length.Value;
        }

        var fileName = type == InboundMessageType.Document
            ? FirstNonBlank(GetString(media, "fileName"), GetString(media, "title"), GetString(envelope, "fileName"))
            : null;

        return new Content(
            type,
            Truncate(GetString(media, "caption"), InboundMessage.TextMaxLength),
            new InboundMedia
            {
                MimeType = mime,
                FileName = Truncate(fileName, InboundMessage.FileNameMaxLength),
                SizeBytes = length is > 0 ? length : null,
                DownloadUrl = s3Url,
                ProviderMediaHandle = handle.Count == 0 ? null : JsonSerializer.Serialize(handle),
            },
            ReplyTo(media));
    }

    private static JsonElement Unwrap(JsonElement message)
    {
        for (var depth = 0; depth < 3; depth++)
        {
            var unwrapped = false;

            foreach (var wrapper in Wrappers)
            {
                if (TryGet(message, wrapper, out var wrapped) && TryGet(wrapped, "message", out var inner))
                {
                    message = inner;
                    unwrapped = true;
                    break;
                }
            }

            if (!unwrapped)
            {
                break;
            }
        }

        return message;
    }

    private static string? ReplyTo(JsonElement content) =>
        TryGet(content, "contextInfo", out var context) ? GetString(context, "stanzaID") : null;

    /// <summary>Premier numéro de messagerie utilisable. Un identifiant LID n'est pas un numéro : il est écarté.</summary>
    private static string? FirstUserPhone(params string?[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (candidate is null)
            {
                continue;
            }

            // Un numéro déjà nu (venant de la conversation) est accepté tel quel.
            if (!candidate.Contains('@'))
            {
                if (candidate.Length > 0 && candidate.All(char.IsAsciiDigit))
                {
                    return candidate;
                }

                continue;
            }

            var phone = PhoneFromJid(candidate, out var server);
            if (phone is not null && server == UserServer)
            {
                return phone;
            }
        }

        return null;
    }

    /// <summary>« 22997000000:12@s.whatsapp.net » donne « 22997000000 » (le suffixe « :12 » est l'appareil).</summary>
    private static string? PhoneFromJid(string? jid, out string? server)
    {
        server = null;

        if (string.IsNullOrWhiteSpace(jid))
        {
            return null;
        }

        var at = jid.IndexOf('@');
        if (at <= 0)
        {
            return null;
        }

        server = jid[(at + 1)..];

        var user = jid[..at];
        var colon = user.IndexOf(':');
        if (colon >= 0)
        {
            user = user[..colon];
        }

        return user.Length > 0 && user.All(char.IsAsciiDigit) ? user : null;
    }

    private static bool IsLid(string server) => string.Equals(server, "lid", StringComparison.OrdinalIgnoreCase);

    private static byte[]? ExtractPayload(RawWebhook webhook)
    {
        var body = webhook.Body.Span;
        if (body.IsEmpty)
        {
            return null;
        }

        var isForm = webhook.Headers.TryGetValue("Content-Type", out var contentType)
            && contentType.Contains("x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase);

        if (!isForm)
        {
            return webhook.Body.ToArray();
        }

        var fields = QueryHelpers.ParseQuery(Encoding.UTF8.GetString(body));

        return fields.TryGetValue("jsonData", out var jsonData) && jsonData.ToString() is { Length: > 0 } json
            ? Encoding.UTF8.GetBytes(json)
            : null;
    }

    private static DateTimeOffset ParseTimestamp(string? value, DateTimeOffset fallback)
    {
        if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed)
            && parsed != default)
        {
            return parsed.ToUniversalTime();
        }

        return fallback.ToUniversalTime();
    }

    private static void AddIfPresent(Dictionary<string, object> target, string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            target[key] = value;
        }
    }

    private static string? FirstNonBlank(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

    private static string? Truncate(string? value, int max) =>
        value is null || value.Length <= max ? value : value[..max];

    private static bool TryGet(JsonElement parent, string name, out JsonElement value)
    {
        value = default;

        if (parent.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        foreach (var property in parent.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)
                && property.Value.ValueKind == JsonValueKind.Object)
            {
                value = property.Value;
                return true;
            }
        }

        return false;
    }

    private static string? GetString(JsonElement parent, string name)
    {
        if (parent.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var property in parent.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)
                && property.Value.ValueKind == JsonValueKind.String)
            {
                return property.Value.GetString();
            }
        }

        return null;
    }

    private static bool GetBool(JsonElement parent, string name)
    {
        if (parent.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        foreach (var property in parent.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return property.Value.ValueKind == JsonValueKind.True;
            }
        }

        return false;
    }

    private static long? GetLong(JsonElement parent, string name)
    {
        if (parent.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var property in parent.EnumerateObject())
        {
            if (!string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            return property.Value.ValueKind switch
            {
                JsonValueKind.Number when property.Value.TryGetInt64(out var number) => number,
                JsonValueKind.String when long.TryParse(property.Value.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) => parsed,
                _ => null,
            };
        }

        return null;
    }
}
