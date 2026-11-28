using Agent24.Channels.Application.Providers;
using Agent24.Channels.Application.Security;
using Agent24.Channels.Infrastructure.Persistence;
using Agent24.Channels.Infrastructure.Wuzapi;
using Agent24.Infrastructure.Core.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Agent24.Channels.Infrastructure;

public static class ChannelsModule
{
    /// <summary>Enregistre les services du module Channels : DbContext, protection des secrets de canal et registre des adaptateurs de fournisseur.</summary>
    public static IServiceCollection AddChannelsModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Agent24Db")
            ?? throw new InvalidOperationException(
                "La chaîne de connexion 'Agent24Db' est requise (rôle agent24_app, jamais le rôle propriétaire : il contourne la RLS).");

        services.AddDbContext<ChannelsDbContext>((sp, options) =>
            options.UseNpgsql(connectionString)
                .AddTenantInterceptors(sp));

        // Sans état : le protecteur de secrets (singleton, enregistré par AddSecretProtection) porte les clés.
        services.AddSingleton<ChannelSecretsService>();

        // Les adaptateurs de fournisseur (IChannelProvider, sans état, en singleton) sont enregistrés par leur propre
        // extension ; le registre les découvre tous et les sert par type de canal.
        services.AddWuzapiChannel(configuration);
        services.AddSingleton<IChannelProviderRegistry, ChannelProviderRegistry>();

        return services;
    }
}
