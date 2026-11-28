using Agent24.Tenancy.Application.Auth;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Agent24.Tenancy.Infrastructure.Auth;

/// <summary>
/// Notifieur provisoire : aucun e-mail n'est encore envoyé (S-17). En développement, le jeton est écrit dans
/// les logs (Seq) pour pouvoir tester le parcours ; ailleurs, rien de secret n'est journalisé.
/// À remplacer par une implémentation d'envoi d'e-mail avant la mise en production.
/// </summary>
public sealed class LogPasswordResetNotifier(
    ILogger<LogPasswordResetNotifier> logger,
    IHostEnvironment environment) : IPasswordResetNotifier
{
    public Task NotifyAsync(string email, string resetToken, DateTime expiresAt, CancellationToken cancellationToken = default)
    {
        if (environment.IsDevelopment())
        {
            logger.LogInformation(
                "[DEV] Réinitialisation du mot de passe de {Email} : jeton {ResetToken} (valide jusqu'à {ExpiresAt:u}).",
                email,
                resetToken,
                expiresAt);
        }
        else
        {
            logger.LogWarning("Une réinitialisation de mot de passe a été demandée mais aucun envoi d'e-mail n'est configuré (S-17).");
        }

        return Task.CompletedTask;
    }
}
