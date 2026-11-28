using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Agent24.Infrastructure.Core.Integration.Outbox;

/// <summary>Boucle de fond du relais.</summary>
internal sealed class OutboxRelayService(
    OutboxRelay relay,
    IOptions<OutboxRelayOptions> options,
    ILogger<OutboxRelayService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!relay.HasSources)
        {
            logger.LogInformation("Aucune outbox déclarée : le relais reste inactif.");
            return;
        }

        var nextCleanup = DateTimeOffset.UtcNow;

        while (!stoppingToken.IsCancellationRequested)
        {
            var moreWork = false;

            try
            {
                moreWork = await relay.RunOnceAsync(stoppingToken);

                if (DateTimeOffset.UtcNow >= nextCleanup)
                {
                    nextCleanup = DateTimeOffset.UtcNow + options.Value.CleanupInterval;
                    await relay.CleanupAsync(stoppingToken);
                }
            }
            catch (Exception) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Erreur du relais d'outbox, nouvel essai au prochain cycle");
            }

            if (!moreWork)
            {
                try
                {
                    await Task.Delay(options.Value.PollingInterval, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }
}
