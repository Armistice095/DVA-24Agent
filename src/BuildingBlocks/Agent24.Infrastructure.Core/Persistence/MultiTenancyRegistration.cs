using Agent24.Application.Abstractions.Tenancy;
using Agent24.Infrastructure.Core.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Agent24.Infrastructure.Core.Persistence;

public static class MultiTenancyRegistration
{
    public static IServiceCollection AddMultiTenancy(this IServiceCollection services)
    {
        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
        services.AddScoped<TenantConnectionInterceptor>();
        services.AddScoped<TenantSaveChangesInterceptor>();
        return services;
    }

    /// <summary>
    /// À appeler dans AddDbContext de chaque module :
    /// services.AddDbContext&lt;MonContext&gt;((sp, options) =&gt; options.UseNpgsql(...).AddTenantInterceptors(sp)).
    /// </summary>
    public static DbContextOptionsBuilder AddTenantInterceptors(
        this DbContextOptionsBuilder builder,
        IServiceProvider serviceProvider) =>
        builder.AddInterceptors(
            serviceProvider.GetRequiredService<TenantConnectionInterceptor>(),
            serviceProvider.GetRequiredService<TenantSaveChangesInterceptor>());
}
