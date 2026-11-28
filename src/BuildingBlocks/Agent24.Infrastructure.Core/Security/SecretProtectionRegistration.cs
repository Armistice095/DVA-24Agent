using Agent24.Application.Abstractions.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Agent24.Infrastructure.Core.Security;

public static class SecretProtectionRegistration
{
    /// <summary>
    /// Enregistre le service de protection des secrets (section « SecretProtection »). La validité des clés est vérifiée
    /// à la première utilisation, pas au démarrage (comme la clé JWT) : un hôte qui n'en a pas besoin, tel le Scheduler,
    /// n'a pas à la configurer.
    /// </summary>
    public static IServiceCollection AddSecretProtection(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<SecretProtectionOptions>().Bind(configuration.GetSection(SecretProtectionOptions.SectionName));
        services.AddSingleton<ISecretProtector, AesGcmSecretProtector>();
        return services;
    }
}
