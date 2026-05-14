using Microsoft.Extensions.Logging;

namespace MyApp.Infrastructure;

public static partial class Log
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "Domain exception: {ExceptionMessage}")]
    public static partial void DomainExceptionOccurred(ILogger logger, string exceptionMessage);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Entity not found: {ExceptionMessage}")]
    public static partial void NotFoundOccurred(ILogger logger, string exceptionMessage);

    [LoggerMessage(Level = LogLevel.Error, Message = "Concurrency conflict: {ExceptionMessage}")]
    public static partial void ConcurrencyConflict(ILogger logger, string exceptionMessage);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception")]
    public static partial void UnhandledException(ILogger logger, Exception exception);
}
