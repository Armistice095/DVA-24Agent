using Microsoft.Extensions.DependencyInjection;

namespace Agent24.Catalog.Infrastructure;

public static class CatalogModule
{
    public static IServiceCollection AddCatalogModule(this IServiceCollection services)
    {
        // Services du module (DbContext, repositories, handlers) : ajoutés au fil des jalons.
        return services;
    }
}
