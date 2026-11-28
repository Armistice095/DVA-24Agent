using Microsoft.Extensions.DependencyInjection;

namespace Agent24.Orders.Infrastructure;

public static class OrdersModule
{
    public static IServiceCollection AddOrdersModule(this IServiceCollection services)
    {
        // Services du module (DbContext, repositories, handlers) : ajoutés au fil des jalons.
        return services;
    }
}
