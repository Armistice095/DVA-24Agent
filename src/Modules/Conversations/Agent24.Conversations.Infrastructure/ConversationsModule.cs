using Microsoft.Extensions.DependencyInjection;

namespace Agent24.Conversations.Infrastructure;

public static class ConversationsModule
{
    public static IServiceCollection AddConversationsModule(this IServiceCollection services)
    {
        // Services du module (DbContext, repositories, handlers) : ajoutés au fil des jalons.
        return services;
    }
}
