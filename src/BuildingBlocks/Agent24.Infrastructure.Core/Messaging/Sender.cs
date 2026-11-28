using System.Collections.Concurrent;
using Agent24.Application.Abstractions.Messaging;

namespace Agent24.Infrastructure.Core.Messaging;

/// <summary>Dispatcher maison (ADR-004) : exécute un handler à travers le pipeline de behaviors.</summary>
internal sealed class Sender(IServiceProvider serviceProvider) : ISender
{
    private static readonly ConcurrentDictionary<Type, object> Wrappers = new();

    public ValueTask<TResponse> Send<TResponse>(
        IRequest<TResponse> request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var wrapper = (RequestHandlerWrapper<TResponse>)Wrappers.GetOrAdd(
            request.GetType(),
            static (requestType, responseType) => Activator.CreateInstance(
                typeof(RequestHandlerWrapper<,>).MakeGenericType(requestType, responseType))!,
            typeof(TResponse));

        return wrapper.Handle(request, serviceProvider, cancellationToken);
    }
}
