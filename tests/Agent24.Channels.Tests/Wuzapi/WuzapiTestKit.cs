using System.Net;
using System.Text;
using Agent24.Channels.Application.Providers;
using Agent24.Channels.Application.Security;
using Agent24.Channels.Domain;
using Agent24.Channels.Infrastructure.Wuzapi;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Agent24.Channels.Tests.Wuzapi;

internal sealed record CapturedRequest(HttpMethod Method, Uri Uri, string? Token, string? Body);

/// <summary>Faux serveur HTTP : enregistre les requêtes (corps lu avant la fin de l'appel) et répond par une fonction.</summary>
internal sealed class StubHandler(Func<HttpRequestMessage, int, HttpResponseMessage> respond) : HttpMessageHandler
{
    private readonly object _lock = new();
    private readonly List<CapturedRequest> _requests = [];

    public IReadOnlyList<CapturedRequest> Requests
    {
        get
        {
            lock (_lock)
            {
                return _requests.ToArray();
            }
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        int count;

        lock (_lock)
        {
            _requests.Add(new CapturedRequest(
                request.Method,
                request.RequestUri!,
                request.Headers.TryGetValues("Token", out var values) ? values.Single() : null,
                body));
            count = _requests.Count;
        }

        return respond(request, count);
    }
}

internal sealed class StubHttpClientFactory(HttpMessageHandler api, HttpMessageHandler? media = null) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) =>
        new(
            name == WuzapiChannelProvider.MediaHttpClientName
                ? media ?? throw new InvalidOperationException("Aucun faux serveur de médias n'a été fourni.")
                : api,
            disposeHandler: false);
}

internal static class WuzapiTestKit
{
    public const string UserToken = "jeton-wuzapi-secret-123";
    public const string WebhookSecret = "secret-de-webhook-de-test-0123456789abcdef";
    public const string BaseUrl = "http://wuzapi.test:8080";

    public static readonly DateTime Now = new(2026, 11, 28, 14, 0, 0, DateTimeKind.Utc);

    public static ChannelSecretsService Secrets { get; } = new(TestSecretProtection.Create());

    public static ChannelConnection NewConnection(
        Guid? tenantId = null,
        IReadOnlyDictionary<string, string>? secrets = null,
        string webhookSecret = WebhookSecret)
    {
        var tenant = tenantId ?? Guid.NewGuid();
        var id = Guid.NewGuid();

        var connection = ChannelConnection.Create(
            id,
            ChannelType.WhatsAppWuzapi,
            "WhatsApp de test",
            Secrets.SealSecrets(tenant, id, secrets ?? new Dictionary<string, string> { ["userToken"] = UserToken }),
            Secrets.SealWebhookSecret(tenant, id, webhookSecret),
            Now);
        connection.AssignTenant(tenant);

        return connection;
    }

    public static WuzapiChannelProvider NewProvider(
        HttpMessageHandler? api = null,
        HttpMessageHandler? media = null,
        WuzapiOptions? options = null) =>
        new(
            new StubHttpClientFactory(api ?? new StubHandler((_, _) => Json(HttpStatusCode.OK, "{}")), media),
            Secrets,
            Options.Create(options ?? new WuzapiOptions { BaseUrl = BaseUrl }),
            NullLogger<WuzapiChannelProvider>.Instance);

    public static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    public static HttpResponseMessage Sent(string id = "3EB0SENT") =>
        Json(HttpStatusCode.OK, $$"""{"code":200,"data":{"Details":"Sent","Id":"{{id}}","Timestamp":"2026-11-28T15:00:01+01:00"},"success":true}""");

    public static RawWebhook Webhook(
        string body,
        IEnumerable<KeyValuePair<string, string>>? headers = null,
        IEnumerable<KeyValuePair<string, string>>? query = null) =>
        RawWebhook.Create(Encoding.UTF8.GetBytes(body), headers, query, new DateTimeOffset(2026, 11, 28, 14, 0, 5, TimeSpan.Zero));
}
