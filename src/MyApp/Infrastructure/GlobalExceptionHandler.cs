using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MyApp.Domain;

namespace MyApp.Infrastructure;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var (statusCode, title) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Not Found"),
            DomainException => (StatusCodes.Status409Conflict, "Domain Rule Violation"),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "Concurrent Modification"),
            _ => (0, (string?)null)
        };

        if (statusCode == 0)
        {
            Log.UnhandledException(logger, exception);
            return false;
        }

        switch (exception)
        {
            case NotFoundException:
                Log.NotFoundOccurred(logger, exception.Message);
                break;
            case DomainException:
                Log.DomainExceptionOccurred(logger, exception.Message);
                break;
            case DbUpdateConcurrencyException:
                Log.ConcurrencyConflict(logger, exception.Message);
                break;
        }

        context.Response.StatusCode = statusCode;
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = exception.Message
        }, cancellationToken);

        return true;
    }
}
