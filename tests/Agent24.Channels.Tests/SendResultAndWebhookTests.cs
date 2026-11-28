using System.Text;
using Agent24.Channels.Application.Providers;
using Agent24.Channels.Contracts.Messages;

namespace Agent24.Channels.Tests;

/// <summary>M1.1.2 : issue d'un envoi et webhook brut (sans base de données).</summary>
public class SendResultAndWebhookTests
{
    [Fact]
    public void Un_envoi_reussi_porte_l_identifiant_du_fournisseur()
    {
        var result = SendResult.Success("wamid.123");

        Assert.True(result.IsSuccess);
        Assert.Equal("wamid.123", result.ExternalMessageId);
        Assert.Null(result.FailureKind);
        Assert.Null(result.Reason);
        Assert.False(result.IsRetryable);
    }

    [Theory]
    [InlineData(SendFailureKind.Transient, true)]
    [InlineData(SendFailureKind.Rejected, false)]
    [InlineData(SendFailureKind.ReplyWindowClosed, false)]
    [InlineData(SendFailureKind.SessionDisconnected, false)]
    public void Seul_un_echec_passager_est_rejouable(SendFailureKind kind, bool retryable)
    {
        var result = SendResult.Failure(kind, "wuzapi.timeout", "Délai dépassé.");

        Assert.False(result.IsSuccess);
        Assert.Equal(kind, result.FailureKind);
        Assert.Equal("wuzapi.timeout", result.Reason!.Code);
        Assert.Null(result.ExternalMessageId);
        Assert.Equal(retryable, result.IsRetryable);
    }

    [Fact]
    public void Les_arguments_invalides_d_un_resultat_sont_refuses()
    {
        Assert.Throws<ArgumentException>(() => SendResult.Success(" "));
        Assert.Throws<ArgumentException>(() => SendResult.Failure(SendFailureKind.Rejected, "", "m"));
        Assert.Throws<ArgumentException>(() => SendResult.Failure(SendFailureKind.Rejected, "c", " "));
        Assert.Throws<ArgumentOutOfRangeException>(() => SendResult.Failure((SendFailureKind)99, "c", "m"));
    }

    [Fact]
    public void Un_webhook_garde_le_corps_octet_pour_octet()
    {
        var body = Encoding.UTF8.GetBytes("{\"a\": 1}\n");

        var webhook = RawWebhook.Create(body, null, null, DateTimeOffset.UtcNow);

        Assert.True(body.AsSpan().SequenceEqual(webhook.Body.Span));
    }

    [Fact]
    public void Les_en_tetes_et_parametres_sont_insensibles_a_la_casse()
    {
        var webhook = RawWebhook.Create(
            ReadOnlyMemory<byte>.Empty,
            new Dictionary<string, string> { ["X-Hub-Signature-256"] = "sha256=abc" },
            new Dictionary<string, string> { ["Token"] = "t-1" },
            DateTimeOffset.UtcNow);

        Assert.Equal("sha256=abc", webhook.Headers["x-hub-signature-256"]);
        Assert.Equal("t-1", webhook.Query["TOKEN"]);
        Assert.False(webhook.Headers.ContainsKey("x-absent"));
    }

    [Fact]
    public void Un_webhook_copie_ses_dictionnaires()
    {
        var headers = new Dictionary<string, string> { ["X-A"] = "1" };

        var webhook = RawWebhook.Create(ReadOnlyMemory<byte>.Empty, headers, null, DateTimeOffset.UtcNow);
        headers["X-A"] = "2";
        headers["X-B"] = "3";

        Assert.Equal("1", webhook.Headers["X-A"]);
        Assert.False(webhook.Headers.ContainsKey("X-B"));
        Assert.Empty(webhook.Query);
    }
}
