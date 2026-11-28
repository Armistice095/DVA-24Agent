using Agent24.CompositionRoot;
using Agent24.Tenancy.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;

namespace Agent24.Api;

/// <summary>
/// Commandes de développement lancées avec <c>dotnet run --project src/Hosts/Agent24.Api -- &lt;commande&gt;</c> :
/// <list type="bullet">
/// <item><c>db:migrate</c> : crée ou met à jour les schémas de tous les modules (rôle propriétaire, chaîne <c>ConnectionStrings:Agent24Admin</c>) ; rejouable.</item>
/// <item><c>db:seed</c> : crée le tenant de démo et son Owner (développement uniquement). Le mot de passe vient de la variable
/// d'environnement <c>AGENT24_SEED_PASSWORD</c> : il n'est jamais écrit dans le code ni dans un fichier.</item>
/// </list>
/// </summary>
internal static class DevCommands
{
    public static bool IsDevCommand(string[] args) =>
        args.Length > 0 && args[0] is "db:migrate" or "db:seed";

    public static async Task RunAsync(string[] args)
    {
        var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
            ?? "Production";

        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile($"appsettings.{environment}.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        switch (args[0])
        {
            case "db:migrate":
                await SchemaMigrator.ApplyAllAsync(Required(configuration, "ConnectionStrings:Agent24Admin"));
                Console.WriteLine("Schémas « tenancy » et « channels » à jour.");
                break;

            case "db:seed":
                await SeedAsync(configuration, environment);
                break;
        }
    }

    private static async Task SeedAsync(IConfiguration configuration, string environment)
    {
        if (!string.Equals(environment, "Development", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("db:seed est réservé à l'environnement Development.");
        }

        var password = Environment.GetEnvironmentVariable("AGENT24_SEED_PASSWORD");
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "Définir le mot de passe de l'Owner dans la variable AGENT24_SEED_PASSWORD (10 caractères minimum), " +
                "par exemple en PowerShell : $env:AGENT24_SEED_PASSWORD = \"...\".");
        }

        var result = await TenancySeeder.SeedAsync(
            Required(configuration, "ConnectionStrings:Agent24Db"),
            configuration["Seed:TenantName"] ?? "DVA Labs Demo",
            configuration["Seed:OwnerEmail"] ?? "owner@24agent.local",
            password);

        Console.WriteLine(result.Created
            ? $"Tenant de démo créé : {result.TenantId}"
            : $"Le tenant de démo existe déjà : {result.TenantId} (rien modifié).");
    }

    private static string Required(IConfiguration configuration, string key) =>
        configuration[key] ?? throw new InvalidOperationException($"Configuration manquante : {key}.");
}
