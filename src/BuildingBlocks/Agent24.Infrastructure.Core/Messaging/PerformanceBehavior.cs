using System.Diagnostics;
using Agent24.Application.Abstractions.Messaging;
using Microsoft.Extensions.Logging;

namespace Agent24.Infrastructure.Core.Messaging;

/// <summary>Signale les demandes lentes (au-delà de 500 ms).</summary>
internal sealed class PerformanceBehavior<TRequest, TResponse>(ILogger<PerformanceBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private const long SlowThresholdMs = 500;

    public async ValueTask<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await next();
        stopwatch.Stop();

        if (stopwatch.ElapsedMilliseconds > SlowThresholdMs)
        {
            logger.LogWarning(
                "{RequestName} a duré {ElapsedMs} ms",
                typeof(TRequest).Name,
                stopwatch.ElapsedMilliseconds);
        }

        return response;
    }
}
