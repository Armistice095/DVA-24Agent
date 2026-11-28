using Microsoft.Extensions.DependencyInjection;

namespace Agent24.Agent.Infrastructure;

public static class AgentModule
{
    public static IServiceCollection AddAgentModule(this IServiceCollection services)
    {
        // Services du module (DbContext, repositories, handlers) : ajoutés au fil des jalons.
        return services;
    }
}
