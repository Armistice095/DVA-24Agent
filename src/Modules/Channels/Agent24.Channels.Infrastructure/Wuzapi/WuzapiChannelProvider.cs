using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Agent24.Application.Abstractions.Security;
using Agent24.Channels.Application.Providers;
using Agent24.Channels.Application.Security;
using Agent24.Channels.Contracts.Messages;
using Agent24.Channels.Contracts.Providers;
using Agent24.Channels.Domain;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;

namespace Agent24.Channels.Infrastructure.Wuzapi;

/// <summary>
/// Adaptateur WhatsApp via une instance Wuzapi (développement et recette uniquement, D-001). Sans état : tout ce qui est
/// propre à un tenant vient de la <see cref="ChannelConnection"/> (secret <c>userToken</c>, secret optionnel <c>baseUrl</c>).
/// </summary>
/// <remarks>
/// <para>
/// <b>Authenticité des webhooks</b> : Wuzapi ne permet pas d'ajouter un en-tête arbitraire. Deux preuves sont acceptées,
/// chacune avec le secret de webhook de la connexion : la signature <c>x-hmac-signature</c> (HMAC-SHA256 du corps brut, à
/// configurer dans Wuzapi avec <c>POST /session/hmac/config</c> et <c>WEBHOOK_FORMAT=json</c>), ou le paramètre d'URL
/// <see cref="WebhookSecretQueryName"/> (le webhook est déclaré avec <c>?secret=…</c>). Une signature présente mais fausse
/// est un refus, sans repli sur l'URL.
/// </para>
/// <para>
/// <b>Médias sortants</b> : Wuzapi n'accepte que du base64 (pas d'URL) pour les images et documents. L'adaptateur télécharge
/// donc le média à l'URL signée, en bornant la taille, puis l'encode. D'où des plafonds de taille plus bas que ceux de WhatsApp.
/// </para>
/// <para>
/// <b>Reprise</b> : l'identifiant du message 24Agent est transmis à Wuzapi (<c>Id</c>), qui le reprend comme identifiant
/// WhatsApp : une nouvelle tentative du même message ne produit pas de doublon. La résilience HTTP (retry sur 408, 429, 5xx
/// et erreurs réseau, délais, coupe-circuit) est portée par le client HTTP nommé <see cref="ApiHttpClientName"/>.
/// </para>
/// </remarks>
public sealed class WuzapiChannelProvider : IChannelProvider
{
    public const string ApiHttpClientName = "wuzapi";
    public const string MediaHttpClientName = "wuzapi-media";

    /// <summary>Nom du paramètre d'URL portant le secret de webhook.</summary>
    public const string WebhookSecretQueryName = "secret";

    private const string HmacHeader = "x-hmac-signature";
    private const string UserTokenKey = "userToken";
    private const string BaseUrlKey = "baseUrl";

    private readonly IHttpClientFactory _httpClients;
    private readonly ChannelSecretsService _secrets;
    private readonly WuzapiOptions _options;
    private readonly ILogger<WuzapiChannelProvider> _logger;

    public WuzapiChannelProvider(
        IHttpClientFactory httpClients,
        ChannelSecretsService secrets,
        IOptions<WuzapiOptions> options,
        ILogger<WuzapiChannelProvider> logger)
    {
        _httpClients = httpClients;
        _secrets = secrets;
        _options = options.Value;
        _logger = logger;
    }

    public ChannelType Type => ChannelType.WhatsAppWuzapi;

    public bool VerifyWebhook(RawWebhook webhook, ChannelConnection connection)
    {
        ArgumentNullException.ThrowIfNull(webhook);
        ArgumentNullException.ThrowIfNull(connection);

        string secret;
        try
        {
            secret = _secrets.OpenWebhookSecret(connection);
        }
        catch (SecretProtectionException)
        {
            _logger.LogError("Secret de webhook illisible pour la connexion {ConnectionId} : webhook refusé.", connection.Id);
            return false;
        }

        if (string.IsNullOrEmpty(secret))
        {
            return false;
        }

        var secretBytes = Encoding.UTF8.GetBytes(secret);

        if (webhook.Headers.TryGetValue(HmacHeader, out var signature))
        {
            using var hmac = new HMACSHA256(secretBytes);
            var expected = hmac.ComputeHash(webhook.Body.ToArray());

            return SignatureMatches(signature, expected);
        }

        return webhook.Query.TryGetValue(WebhookSecretQueryName, out var provided)
            && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(provided), secretBytes);
    }

    public Task<InboundMessage?> ParseWebhookAsync(RawWebhook webhook, ChannelConnection connection, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(webhook);

        var message = WuzapiWebhookParser.Parse(webhook, out var ignoredReason);

        if (message is null)
        {
            // Pas de contenu du message ici : seulement le motif.
            _logger.LogDebug("Webhook Wuzapi ignoré : {Reason}.", ignoredReason);
        }

        return Task.FromResult(message);
    }

    public Task<ProviderCapabilities> GetCapabilitiesAsync(ChannelConnection connection, CancellationToken ct) =>
        Task.FromResult(new ProviderCapabilities
        {
            SupportsReadReceipts = true,
            SupportsTypingIndicator = true,
            TypingRefreshInterval = _options.TypingRefreshInterval,
            ReplyWindow = null,
            MaxTextLength = 4_096,
            MaxCaptionLength = 1_024,

            // Wuzapi n'accepte que PNG et JPEG en image ; tout type pour un document.
            Image = new MediaLimits { MaxBytes = _options.MaxImageBytes, AllowedMimeTypes = ["image/jpeg", "image/png"] },
            Document = new MediaLimits { MaxBytes = _options.MaxDocumentBytes },
        });

    public async Task<SendResult> SendAsync(OutboundMessage message, ChannelConnection connection, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(connection);

        var validation = message.Validate();
        if (validation.IsFailure)
        {
            return SendResult.Failure(SendFailureKind.Rejected, "wuzapi.invalid_message", validation.Error.Message);
        }

        if (!TryResolveTarget(connection, out var target, out var targetFailure))
        {
            return targetFailure!;
        }

        var clientId = message.ClientMessageId.ToString("N").ToUpperInvariant();
        var body = new Dictionary<string, object?>
        {
            ["Phone"] = message.RecipientId,
            ["Id"] = clientId,
        };

        string path;

        switch (message.Type)
        {
            case OutboundMessageType.Text:
                path = "/chat/send/text";
                body["Body"] = message.Text;
                break;

            case OutboundMessageType.Image:
            case OutboundMessageType.Document:
                var limit = message.Type == OutboundMessageType.Image ? _options.MaxImageBytes : _options.MaxDocumentBytes;
                var download = await DownloadMediaAsync(message.Media!, limit, ct).ConfigureAwait(false);
                if (download.Failure is { } downloadFailure)
                {
                    return downloadFailure;
                }

                var dataUri = $"data:{message.Media!.MimeType};base64,{Convert.ToBase64String(download.Bytes!)}";

                if (message.Type == OutboundMessageType.Image)
                {
                    path = "/chat/send/image";
                    body["Image"] = dataUri;
                }
                else
                {
                    path = "/chat/send/document";
                    body["Document"] = dataUri;
                    body["FileName"] = message.Media.FileName;
                }

                if (!string.IsNullOrWhiteSpace(message.Text))
                {
                    body["Caption"] = message.Text;
                }

                break;

            default:
                return SendResult.Failure(
                    SendFailureKind.Rejected, "wuzapi.unsupported_type", $"Type de message non géré par Wuzapi : {message.Type}.");
        }

        if (message.Type == OutboundMessageType.Text && !string.IsNullOrWhiteSpace(message.ReplyToExternalMessageId))
        {
            body["ContextInfo"] = new Dictionary<string, string>
            {
                ["StanzaId"] = message.ReplyToExternalMessageId,
                ["Participant"] = $"{message.RecipientId}@s.whatsapp.net",
            };
        }

        return await PostSendAsync(target!, path, body, clientId, ct).ConfigureAwait(false);
    }

    public async Task MarkAsReadAsync(string contactId, string externalMessageId, ChannelConnection connection, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(connection);

        if (string.IsNullOrWhiteSpace(contactId) || string.IsNullOrWhiteSpace(externalMessageId)
            || !TryResolveTarget(connection, out var target, out _))
        {
            return;
        }

        var jid = $"{contactId}@s.whatsapp.net";

        // Champs récents (ChatPhone, SenderPhone) et anciens (Chat, Sender) : la version de Wuzapi n'est pas figée.
        await PostBestEffortAsync(
            target!,
            "/chat/markread",
            new Dictionary<string, object?>
            {
                ["Id"] = new[] { externalMessageId },
                ["ChatPhone"] = contactId,
                ["SenderPhone"] = contactId,
                ["Chat"] = jid,
                ["Sender"] = jid,
            },
            "accusé de lecture",
            ct).ConfigureAwait(false);
    }

    public async Task SetPresenceAsync(PresenceState state, string recipientId, ChannelConnection connection, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(connection);

        if (string.IsNullOrWhiteSpace(recipientId) || !TryResolveTarget(connection, out var target, out _))
        {
            return;
        }

        await PostBestEffortAsync(
            target!,
            "/chat/presence",
            new Dictionary<string, object?>
            {
                ["Phone"] = recipientId,
                ["State"] = state == PresenceState.Composing ? "composing" : "paused",
            },
            "présence",
            ct).ConfigureAwait(false);
    }

    private sealed record Target(Uri BaseUri, string UserToken);

    /// <summary>Lit l'adresse de l'instance et le jeton de la connexion. L'échec est déjà un <see cref="SendResult"/>.</summary>
    private bool TryResolveTarget(ChannelConnection connection, out Target? target, out SendResult? failure)
    {
        target = null;
        failure = null;

        IReadOnlyDictionary<string, string> secrets;
        try
        {
            secrets = _secrets.OpenSecrets(connection);
        }
        catch (SecretProtectionException)
        {
            _logger.LogError("Secrets illisibles pour la connexion {ConnectionId}.", connection.Id);
            failure = SendResult.Failure(
                SendFailureKind.Rejected, "wuzapi.secrets_unreadable", "Les secrets de la connexion sont illisibles.");
            return false;
        }

        if (!secrets.TryGetValue(UserTokenKey, out var token) || string.IsNullOrWhiteSpace(token))
        {
            failure = SendResult.Failure(
                SendFailureKind.SessionDisconnected, "wuzapi.token_missing", "Le jeton Wuzapi de la connexion est absent.");
            return false;
        }

        var baseUrl = secrets.TryGetValue(BaseUrlKey, out var perConnection) && !string.IsNullOrWhiteSpace(perConnection)
            ? perConnection
            : _options.BaseUrl;

        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri)
            || (baseUri.Scheme != Uri.UriSchemeHttp && baseUri.Scheme != Uri.UriSchemeHttps))
        {
            failure = SendResult.Failure(
                SendFailureKind.Rejected, "wuzapi.base_url_invalid", "L'adresse de l'instance Wuzapi est absente ou invalide.");
            return false;
        }

        target = new Target(baseUri, token);
        return true;
    }

    private async Task<SendResult> PostSendAsync(
        Target target, string path, Dictionary<string, object?> body, string clientId, CancellationToken ct)
    {
        try
        {
            using var request = BuildRequest(target, path, body);
            using var response = await _httpClients.CreateClient(ApiHttpClientName)
                .SendAsync(request, ct).ConfigureAwait(false);

            var text = await ReadBoundedAsync(response, ct).ConfigureAwait(false);

            if (response.IsSuccessStatusCode && !ReportsFailure(text))
            {
                // Wuzapi reprend l'Id fourni ; à défaut on garde le nôtre, que la réponse le confirme ou non.
                return SendResult.Success(ReadMessageId(text) ?? clientId);
            }

            return Classify(response.StatusCode, text);
        }
        catch (Exception ex) when (IsTransportFailure(ex, ct))
        {
            // Le message de l'exception peut contenir l'adresse de l'instance : on n'en journalise que le type.
            _logger.LogWarning("Appel Wuzapi {Path} impossible ({ExceptionType}).", path, ex.GetType().Name);
            return SendResult.Failure(
                SendFailureKind.Transient, "wuzapi.unreachable", "Wuzapi est injoignable ou n'a pas répondu à temps.");
        }
    }

    private async Task PostBestEffortAsync(
        Target target, string path, Dictionary<string, object?> body, string label, CancellationToken ct)
    {
        try
        {
            using var request = BuildRequest(target, path, body);
            using var response = await _httpClients.CreateClient(ApiHttpClientName)
                .SendAsync(request, ct).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Wuzapi a refusé l'opération « {Operation} » (HTTP {Status}).", label, (int)response.StatusCode);
            }
        }
        catch (Exception ex) when (IsTransportFailure(ex, ct))
        {
            _logger.LogWarning("Opération « {Operation} » impossible ({ExceptionType}).", label, ex.GetType().Name);
        }
    }

    private static HttpRequestMessage BuildRequest(Target target, string path, Dictionary<string, object?> body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(target.BaseUri, path))
        {
            // Sérialisation explicite : les noms de champs de Wuzapi (Phone, Body, ChatPhone…) ne doivent subir aucune politique de casse.
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation("Token", target.UserToken);

        return request;
    }

    /// <summary>Panne de transport (réseau, délai, coupe-circuit ouvert), pas une annulation voulue par l'appelant.</summary>
    private static bool IsTransportFailure(Exception ex, CancellationToken ct) =>
        ex is HttpRequestException
        || ex is ExecutionRejectedException
        || (ex is OperationCanceledException && !ct.IsCancellationRequested);

    private static SendResult Classify(HttpStatusCode status, string body)
    {
        var code = (int)status;
        var error = ReadError(body);

        if (status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden || LooksLikeLostSession(error))
        {
            return SendResult.Failure(
                SendFailureKind.SessionDisconnected,
                "wuzapi.session_disconnected",
                "La session WhatsApp est déconnectée ou le jeton Wuzapi est refusé : un nouveau couplage est nécessaire.");
        }

        if (status == HttpStatusCode.RequestTimeout || status == HttpStatusCode.TooManyRequests || code >= 500)
        {
            return SendResult.Failure(
                SendFailureKind.Transient, "wuzapi.transient", $"Échec passager de Wuzapi (HTTP {code}).");
        }

        // Le texte d'erreur de Wuzapi décrit l'échec sans contenir de secret ; il est borné par prudence.
        var detail = string.IsNullOrWhiteSpace(error) ? string.Empty : $" : {Truncate(error, 200)}";

        return SendResult.Failure(SendFailureKind.Rejected, "wuzapi.rejected", $"Refus de Wuzapi (HTTP {code}){detail}");
    }

    private static bool LooksLikeLostSession(string? error) =>
        error is not null
        && (error.Contains("no session", StringComparison.OrdinalIgnoreCase)
            || error.Contains("not connected", StringComparison.OrdinalIgnoreCase)
            || error.Contains("not logged in", StringComparison.OrdinalIgnoreCase)
            || error.Contains("disconnected", StringComparison.OrdinalIgnoreCase));

    private static bool ReportsFailure(string body)
    {
        using var document = TryParse(body);

        return document is not null
            && document.RootElement.ValueKind == JsonValueKind.Object
            && document.RootElement.TryGetProperty("success", out var success)
            && success.ValueKind == JsonValueKind.False;
    }

    private static string? ReadMessageId(string body)
    {
        using var document = TryParse(body);

        if (document is not null
            && document.RootElement.ValueKind == JsonValueKind.Object
            && document.RootElement.TryGetProperty("data", out var data)
            && data.ValueKind == JsonValueKind.Object
            && data.TryGetProperty("Id", out var id)
            && id.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(id.GetString()))
        {
            return id.GetString();
        }

        return null;
    }

    private static string? ReadError(string body)
    {
        using var document = TryParse(body);

        if (document is not null
            && document.RootElement.ValueKind == JsonValueKind.Object
            && document.RootElement.TryGetProperty("error", out var error)
            && error.ValueKind == JsonValueKind.String)
        {
            return error.GetString();
        }

        return null;
    }

    private static JsonDocument? TryParse(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            return JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static async Task<string> ReadBoundedAsync(HttpResponseMessage response, CancellationToken ct)
    {
        const int maxChars = 16 * 1024;

        var text = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

        return text.Length <= maxChars ? text : text[..maxChars];
    }

    private async Task<(byte[]? Bytes, SendResult? Failure)> DownloadMediaAsync(OutboundMedia media, long maxBytes, CancellationToken ct)
    {
        try
        {
            using var response = await _httpClients.CreateClient(MediaHttpClientName)
                .GetAsync(media.Url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                // 4xx : l'URL signée a expiré ou le fichier a disparu ; 5xx : panne passagère du stockage.
                var kind = (int)response.StatusCode >= 500 ? SendFailureKind.Transient : SendFailureKind.Rejected;

                return (null, SendResult.Failure(
                    kind, "wuzapi.media_unavailable", $"Le média à envoyer est inaccessible (HTTP {(int)response.StatusCode})."));
            }

            if (response.Content.Headers.ContentLength > maxBytes)
            {
                return (null, TooLarge(maxBytes));
            }

            await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var buffer = new MemoryStream();
            var chunk = new byte[81_920];
            int read;

            while ((read = await stream.ReadAsync(chunk, ct).ConfigureAwait(false)) > 0)
            {
                if (buffer.Length + read > maxBytes)
                {
                    return (null, TooLarge(maxBytes));
                }

                buffer.Write(chunk, 0, read);
            }

            return buffer.Length == 0
                ? (null, SendResult.Failure(SendFailureKind.Rejected, "wuzapi.media_empty", "Le média à envoyer est vide."))
                : (buffer.ToArray(), null);
        }
        catch (Exception ex) when (IsTransportFailure(ex, ct))
        {
            _logger.LogWarning("Téléchargement du média à envoyer impossible ({ExceptionType}).", ex.GetType().Name);

            return (null, SendResult.Failure(
                SendFailureKind.Transient, "wuzapi.media_unreachable", "Le stockage du média n'a pas répondu."));
        }
    }

    private static SendResult TooLarge(long maxBytes) =>
        SendResult.Failure(
            SendFailureKind.Rejected,
            "wuzapi.media_too_large",
            $"Le média dépasse la taille acceptée par l'adaptateur Wuzapi ({maxBytes} octets).");

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];

    /// <summary>Compare la signature reçue (hexadécimale ou base64) au HMAC attendu, en temps constant.</summary>
    private static bool SignatureMatches(string provided, byte[] expected)
    {
        var value = provided.Trim();

        // Certaines implémentations préfixent la valeur (« sha256=… »).
        if (value.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase))
        {
            value = value["sha256=".Length..];
        }

        if (value.Length == expected.Length * 2)
        {
            try
            {
                return CryptographicOperations.FixedTimeEquals(Convert.FromHexString(value), expected);
            }
            catch (FormatException)
            {
                return false;
            }
        }

        try
        {
            return CryptographicOperations.FixedTimeEquals(Convert.FromBase64String(value), expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
