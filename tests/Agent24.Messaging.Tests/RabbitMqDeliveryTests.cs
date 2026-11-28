using Agent24.Infrastructure.Core.Integration.RabbitMq;
using RabbitMQ.Client;
using static Agent24.Messaging.Tests.MessagingHarness;

namespace Agent24.Messaging.Tests;

/// <summary>Parcours de bout en bout sur PostgreSQL et RabbitMQ réels.</summary>
public class RabbitMqDeliveryTests
{
    [Fact]
    public async Task Un_message_de_l_outbox_est_consomme_dans_le_tenant_de_l_emetteur()
    {
        await using var harness = await CreateAsync();
        var tenant = Guid.NewGuid();
        await harness.StartConsumersAsync();
        await harness.PublishThroughOutboxAsync(tenant, "bout-en-bout");

        await harness.CreateRelay(harness.CreatePublisher()).RunOnceAsync(CancellationToken.None);

        await EventuallyAsync(
            async () => await harness.CountWidgetsAsync("bout-en-bout", tenant) == 1,
            "widget créé par le consommateur");
        Assert.Equal(1, await harness.ScalarAsync(
            "SELECT count(*) FROM test.outbox_messages WHERE processed_at IS NOT NULL"));
    }

    /// <summary>CS-M0.3 : crash entre la confirmation du broker et le marquage de la ligne.</summary>
    [Fact]
    public async Task Apres_un_crash_du_relais_le_message_est_republie_mais_n_a_qu_un_effet()
    {
        await using var harness = await CreateAsync();
        var tenant = Guid.NewGuid();
        var queue = harness.Topology.QueueOf(ConsumerName);
        await harness.PublishThroughOutboxAsync(tenant, "rescape");

        var crashing = new CrashAfterPublish(harness.CreatePublisher(), harness.KillRelayConnectionsAsync);
        await Assert.ThrowsAnyAsync<Exception>(() =>
            harness.CreateRelay(crashing).RunOnceAsync(CancellationToken.None));

        Assert.Equal(1, await harness.ScalarAsync(
            "SELECT count(*) FROM test.outbox_messages WHERE processed_at IS NULL"));

        // Redémarrage : un nouveau relais reprend la ligne restée en attente.
        var relay = harness.CreateRelay(harness.CreatePublisher());
        await relay.RunOnceAsync(CancellationToken.None);
        await EventuallyAsync(
            async () => await harness.MessageCountAsync(queue) == 2,
            "deux exemplaires dans la file");

        // Une sentinelle, publiée après, prouve que les deux exemplaires ont été traités.
        await harness.PublishThroughOutboxAsync(tenant, "sentinelle");
        await relay.RunOnceAsync(CancellationToken.None);
        await harness.StartConsumersAsync();

        await EventuallyAsync(
            async () => await harness.CountWidgetsAsync("sentinelle") == 1,
            "sentinelle traitée");
        Assert.Equal(1, await harness.CountWidgetsAsync("rescape"));
        Assert.Equal(1, harness.Probe.Attempts("rescape"));
    }

    [Fact]
    public async Task Un_message_recu_dix_fois_ne_produit_qu_un_effet()
    {
        await using var harness = await CreateAsync();
        var tenant = Guid.NewGuid();
        var publisher = harness.CreatePublisher();
        var envelope = Envelope(tenant, "repete");
        await harness.StartConsumersAsync();

        for (var i = 0; i < 10; i++)
        {
            await publisher.PublishAsync(envelope, CancellationToken.None);
        }

        await publisher.PublishAsync(Envelope(tenant, "sentinelle"), CancellationToken.None);

        await EventuallyAsync(
            async () => await harness.CountWidgetsAsync("sentinelle") == 1,
            "sentinelle traitée");
        Assert.Equal(1, await harness.CountWidgetsAsync("repete"));
        Assert.Equal(1, harness.Probe.Attempts("repete"));
    }

    [Fact]
    public async Task Un_echec_passager_est_retente_puis_reussit_sans_effet_en_double()
    {
        await using var harness = await CreateAsync();
        harness.Probe.FailFirst("passager", 2);
        await harness.StartConsumersAsync();

        await harness.CreatePublisher().PublishAsync(Envelope(Guid.NewGuid(), "passager"), CancellationToken.None);

        await EventuallyAsync(
            async () => await harness.CountWidgetsAsync("passager") == 1,
            "réussite à la troisième tentative");
        Assert.Equal(3, harness.Probe.Attempts("passager"));
    }

    [Fact]
    public async Task Un_message_toujours_en_echec_finit_en_dead_letter()
    {
        await using var harness = await CreateAsync();
        harness.Probe.FailFirst("poison", int.MaxValue);
        await harness.StartConsumersAsync();

        await harness.CreatePublisher().PublishAsync(Envelope(Guid.NewGuid(), "poison"), CancellationToken.None);

        var deadLetters = harness.Topology.DeadLetterQueueOf(ConsumerName);
        await EventuallyAsync(
            async () => await harness.MessageCountAsync(deadLetters) == 1,
            "message en dead-letter");

        // Première livraison plus DeliveryLimit nouvelles tentatives.
        Assert.Equal(harness.Rabbit.DeliveryLimit + 1, harness.Probe.Attempts("poison"));
        Assert.Equal(0, await harness.CountWidgetsAsync("poison"));
    }

    [Fact]
    public async Task Un_message_sans_tenant_part_en_dead_letter_sans_etre_traite()
    {
        await using var harness = await CreateAsync();
        await harness.StartConsumersAsync();

        await using (var channel = await harness.OpenChannelAsync())
        {
            var properties = new BasicProperties { MessageId = Guid.NewGuid().ToString(), Type = MessageType };
            await channel.BasicPublishAsync(
                harness.Topology.EventsExchange,
                MessageType,
                mandatory: true,
                basicProperties: properties,
                body: "{\"name\":\"anonyme\"}"u8.ToArray());
        }

        var deadLetters = harness.Topology.DeadLetterQueueOf(ConsumerName);
        await EventuallyAsync(
            async () => await harness.MessageCountAsync(deadLetters) == 1,
            "message en dead-letter");
        Assert.Equal(0, harness.Probe.Attempts("anonyme"));
    }

    [Fact]
    public async Task Un_message_que_personne_n_ecoute_est_conserve()
    {
        await using var harness = await CreateAsync();
        var envelope = Envelope(Guid.NewGuid(), "ignore") with { Type = "test.nobody-listens.v1" };

        await harness.CreatePublisher().PublishAsync(envelope, CancellationToken.None);

        await EventuallyAsync(
            async () => await harness.MessageCountAsync(harness.Topology.UnroutedQueue) == 1,
            "message dans la file des non routés");
    }

    private sealed class CrashAfterPublish(IMessagePublisher inner, Func<Task> crash) : IMessagePublisher
    {
        public async Task PublishAsync(MessageEnvelope envelope, CancellationToken cancellationToken)
        {
            await inner.PublishAsync(envelope, cancellationToken);
            await crash();
        }
    }
}
