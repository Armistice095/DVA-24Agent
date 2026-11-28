using System.Collections.Concurrent;
using Agent24.Infrastructure.Core.Integration.Inbox;
using Agent24.Infrastructure.Core.Integration.RabbitMq;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agent24.Messaging.Tests;

/// <summary>Garanties de l'outbox, du relais et de l'inbox, sur PostgreSQL seul.</summary>
public class OutboxInboxTests
{
    private const string PendingSql = "SELECT count(*) FROM test.outbox_messages WHERE processed_at IS NULL";

    [Fact]
    public async Task Le_message_et_les_donnees_sont_enregistres_ensemble_ou_pas_du_tout()
    {
        await using var harness = await MessagingHarness.CreateAsync();
        var tenant = Guid.NewGuid();
        var id = Guid.NewGuid();

        await harness.InTenantScopeAsync(tenant, async db =>
        {
            db.Widgets.Add(new Widget(id, "premier"));
            db.Publish(new WidgetRequested("premier"));
            await db.SaveChangesAsync();
        });

        // La clé primaire en double fait échouer la sauvegarde : le message ne doit pas rester seul.
        await harness.InTenantScopeAsync(tenant, async db =>
        {
            db.Widgets.Add(new Widget(id, "doublon"));
            db.Publish(new WidgetRequested("doublon"));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        });

        Assert.Equal(1, await harness.ScalarAsync("SELECT count(*) FROM test.widgets"));
        Assert.Equal(1, await harness.ScalarAsync("SELECT count(*) FROM test.outbox_messages"));
    }

    [Fact]
    public async Task L_application_ne_peut_ni_usurper_un_tenant_ni_modifier_l_outbox()
    {
        await using var harness = await MessagingHarness.CreateAsync();
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        await harness.PublishThroughOutboxAsync(a, "a");

        await harness.InTenantScopeAsync(b, async db =>
        {
            var visible = await db.Database
                .SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM test.outbox_messages")
                .SingleAsync();
            Assert.Equal(0, visible);
        });

        await harness.InTenantScopeAsync(b, async db =>
        {
            var insert = await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlAsync(
                $"INSERT INTO test.outbox_messages (id, tenant_id, type, payload, occurred_on, correlation_id) VALUES ({Guid.NewGuid()}, {a}, 'x', '{{}}', now(), 'c')"));
            Assert.Equal("42501", SqlStateOf(insert));
        });

        await harness.InTenantScopeAsync(a, async db =>
        {
            var update = await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync(
                "UPDATE test.outbox_messages SET processed_at = now()"));
            Assert.Equal("42501", SqlStateOf(update));
        });
    }

    [Fact]
    public async Task Huit_livraisons_simultanees_du_meme_message_ne_produisent_qu_un_effet()
    {
        await using var harness = await MessagingHarness.CreateAsync();
        var envelope = MessagingHarness.Envelope(Guid.NewGuid(), "simultane");
        harness.Probe.Delay = TimeSpan.FromMilliseconds(200);

        var outcomes = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ =>
            Task.Run(() => harness.Processor.ProcessAsync(harness.Registration, envelope, CancellationToken.None))));

        Assert.Equal(1, outcomes.Count(o => o == ProcessingOutcome.Processed));
        Assert.Equal(7, outcomes.Count(o => o == ProcessingOutcome.Duplicate));
        Assert.Equal(1, harness.Probe.Attempts("simultane"));
        Assert.Equal(1, await harness.CountWidgetsAsync("simultane"));
    }

    [Fact]
    public async Task Un_traitement_en_echec_ne_laisse_ni_effet_ni_trace_et_peut_etre_rejoue()
    {
        await using var harness = await MessagingHarness.CreateAsync();
        var envelope = MessagingHarness.Envelope(Guid.NewGuid(), "fragile");
        harness.Probe.FailFirst("fragile", 1);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            harness.Processor.ProcessAsync(harness.Registration, envelope, CancellationToken.None));

        Assert.Equal(0, await harness.CountWidgetsAsync("fragile"));
        Assert.Equal(0, await harness.ScalarAsync("SELECT count(*) FROM test.inbox_messages"));

        var outcome = await harness.Processor.ProcessAsync(harness.Registration, envelope, CancellationToken.None);

        Assert.Equal(ProcessingOutcome.Processed, outcome);
        Assert.Equal(1, await harness.CountWidgetsAsync("fragile"));
    }

    [Fact]
    public async Task Le_relais_conserve_le_message_quand_le_broker_est_injoignable()
    {
        await using var harness = await MessagingHarness.CreateAsync();
        await harness.PublishThroughOutboxAsync(Guid.NewGuid(), "patient");

        var unreachable = harness.CreatePublisher(new RabbitMqOptions
        {
            Port = 1,
            Username = "x",
            Password = "x",
            PublishTimeout = TimeSpan.FromSeconds(2),
        });
        await harness.CreateRelay(unreachable).RunOnceAsync(CancellationToken.None);

        Assert.Equal(1, await harness.ScalarAsync(PendingSql));
        Assert.Equal(1, await harness.ScalarAsync(
            "SELECT count(*) FROM test.outbox_messages WHERE attempts = 1 AND last_error IS NOT NULL"));

        var healthy = new RecordingPublisher();
        var relay = harness.CreateRelay(healthy);
        await MessagingHarness.EventuallyAsync(
            async () =>
            {
                await relay.RunOnceAsync(CancellationToken.None);
                return await harness.ScalarAsync(PendingSql) == 0;
            },
            "message publié après le retour du broker");

        Assert.Single(healthy.Published);
    }

    [Fact]
    public async Task Deux_relais_en_parallele_ne_publient_pas_deux_fois()
    {
        await using var harness = await MessagingHarness.CreateAsync();
        var tenant = Guid.NewGuid();
        await harness.InTenantScopeAsync(tenant, async db =>
        {
            for (var i = 0; i < 40; i++)
            {
                db.Publish(new WidgetRequested($"lot-{i}"));
            }

            await db.SaveChangesAsync();
        });

        var publisher = new RecordingPublisher { Delay = TimeSpan.FromMilliseconds(5) };

        await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(async () =>
        {
            var relay = harness.CreateRelay(publisher, batchSize: 5);
            while (await relay.RunOnceAsync(CancellationToken.None))
            {
            }
        })));

        Assert.Equal(40, publisher.Published.Count);
        Assert.Equal(40, publisher.Published.Select(e => e.MessageId).Distinct().Count());
        Assert.Equal(0, await harness.ScalarAsync(PendingSql));
    }

    private static string? SqlStateOf(Exception? exception)
    {
        while (exception is not null)
        {
            if (exception is PostgresException postgres)
            {
                return postgres.SqlState;
            }

            exception = exception.InnerException;
        }

        return null;
    }
}

internal sealed class RecordingPublisher : IMessagePublisher
{
    public ConcurrentQueue<MessageEnvelope> Published { get; } = new();

    public TimeSpan Delay { get; init; } = TimeSpan.Zero;

    public async Task PublishAsync(MessageEnvelope envelope, CancellationToken cancellationToken)
    {
        await Task.Delay(Delay, cancellationToken);
        Published.Enqueue(envelope);
    }
}
