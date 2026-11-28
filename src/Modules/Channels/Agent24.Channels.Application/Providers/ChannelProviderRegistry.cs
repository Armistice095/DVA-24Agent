using Agent24.Channels.Domain;
using Agent24.SharedKernel;

namespace Agent24.Channels.Application.Providers;

/// <summary>Retrouve l'adaptateur d'un type de canal : le seul endroit qui connaît la correspondance type, adaptateur.</summary>
public interface IChannelProviderRegistry
{
    /// <summary>Adaptateur du type demandé, ou une erreur <c>NotFound</c> si aucun n'est enregistré.</summary>
    Result<IChannelProvider> Resolve(ChannelType type);
}

/// <summary>
/// Registre alimenté par tous les <see cref="IChannelProvider"/> enregistrés dans le conteneur.
/// Ajouter un fournisseur, c'est enregistrer son adaptateur : aucune autre modification.
/// </summary>
public sealed class ChannelProviderRegistry : IChannelProviderRegistry
{
    private readonly Dictionary<ChannelType, IChannelProvider> _providers = new();

    /// <exception cref="InvalidOperationException">Deux adaptateurs déclarent le même type de canal.</exception>
    public ChannelProviderRegistry(IEnumerable<IChannelProvider> providers)
    {
        ArgumentNullException.ThrowIfNull(providers);

        foreach (var provider in providers)
        {
            if (!_providers.TryAdd(provider.Type, provider))
            {
                throw new InvalidOperationException(
                    $"Plusieurs adaptateurs de canal sont enregistrés pour le type {provider.Type} : un seul est permis.");
            }
        }
    }

    public Result<IChannelProvider> Resolve(ChannelType type) =>
        _providers.TryGetValue(type, out var provider)
            ? Result.Success(provider)
            : Result.Failure<IChannelProvider>(Error.NotFound(
                "channels.provider_not_found",
                $"Aucun adaptateur n'est disponible pour le canal {type}."));
}
