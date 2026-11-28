using Microsoft.Extensions.DependencyInjection;

namespace Agent24.Payments.Infrastructure;

public static class PaymentsModule
{
    public static IServiceCollection AddPaymentsModule(this IServiceCollection services)
    {
        // Services du module (DbContext, repositories, handlers) : ajoutés au fil des jalons.
        return services;
    }
}
