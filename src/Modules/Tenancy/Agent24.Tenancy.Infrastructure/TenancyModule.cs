using Agent24.Infrastructure.Core.Auth;
using Agent24.Infrastructure.Core.Persistence;
using Agent24.Tenancy.Application.Auth;
using Agent24.Tenancy.Infrastructure.Auth;
using Agent24.Tenancy.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Agent24.Tenancy.Infrastructure;

public static class TenancyModule
{
    /// <summary>Enregistre les services du module Tenancy : DbContext, authentification JWT, notifieur de réinitialisation.</summary>
    public static IServiceCollection AddTenancyModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Agent24Db")
            ?? throw new InvalidOperationException(
                "La chaîne de connexion 'Agent24Db' est requise (rôle agent24_app, jamais le rôle propriétaire : il contourne la RLS).");

        services.AddDbContext<TenancyDbContext>((sp, options) =>
            options.UseNpgsql(connectionString)
                .AddTenantInterceptors(sp));

        // La validité de la clé est vérifiée à l'usage (API, émission de jeton), pas au démarrage : le Worker n'en a pas besoin.
        services.AddOptions<JwtOptions>().Bind(configuration.GetSection(JwtOptions.SectionName));

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IPasswordResetNotifier, LogPasswordResetNotifier>();
        services.AddSingleton<ITimeProvider, SystemTimeProvider>();

        return services;
    }
}
