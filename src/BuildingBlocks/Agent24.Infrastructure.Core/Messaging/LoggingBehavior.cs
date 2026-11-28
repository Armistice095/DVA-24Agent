using Agent24.Application.Abstractions.Messaging;
using Agent24.SharedKernel;
using Microsoft.Extensions.Logging;

namespace Agent24.Infrastructure.Core.Messaging;

/// <summary>Journalise chaque demande et signale les échecs métier.</summary>
internal sealed class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async ValueTask<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        logger.LogInformation("Exécution de {RequestName}", requestName);

        var response = await next();

        if (response is Result { IsFailure: true } failure)
        {
            logger.LogWarning(
                "{RequestName} a échoué : {ErrorCode} ({ErrorType})",
                requestName,
                failure.Error.Code,
                failure.Error.Type);
        }

        return response;
    }
}
