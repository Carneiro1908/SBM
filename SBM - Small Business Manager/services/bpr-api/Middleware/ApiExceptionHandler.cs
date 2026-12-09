using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SBM.BprApi.Services;

namespace SBM.BprApi.Middleware;

/// <summary>Expected domain state conflict that can be safely returned as HTTP 409.</summary>
public sealed class DomainConflictException(string message, Exception? innerException = null)
    : Exception(message, innerException);

/// <summary>Converts unexpected request failures into a traceable RFC 9457 response.</summary>
public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
            return false;

        var (statusCode, title, detail) = Classify(exception);
        if (statusCode >= 500)
            logger.LogError(exception,
                "BPR API request failure. Status={StatusCode} TraceId={TraceId} Method={Method} Path={Path}",
                statusCode, httpContext.TraceIdentifier, httpContext.Request.Method, httpContext.Request.Path);
        else
            logger.LogWarning(exception,
                "BPR API request failure. Status={StatusCode} TraceId={TraceId} Method={Method} Path={Path}",
                statusCode, httpContext.TraceIdentifier, httpContext.Request.Method, httpContext.Request.Path);

        var problem = Results.Problem(
            statusCode: statusCode,
            title: title,
            detail: detail,
            extensions: new Dictionary<string, object?>
            {
                ["traceId"] = httpContext.TraceIdentifier
            });
        await problem.ExecuteAsync(httpContext);
        return true;
    }

    private static (int StatusCode, string Title, string? Detail) Classify(Exception exception)
    {
        if (exception is ArgumentException)
            return (StatusCodes.Status400BadRequest, "The request is invalid.", exception.Message);
        if (exception is KeyNotFoundException)
            return (StatusCodes.Status404NotFound, "The requested resource was not found.", exception.Message);
        if (exception is DomainConflictException or PosImportAlreadyExistsException)
            return (StatusCodes.Status409Conflict, "The request conflicts with the current state.", exception.Message);

        var postgres = exception switch
        {
            PostgresException direct => direct,
            DbUpdateException { InnerException: PostgresException inner } => inner,
            _ => null
        };
        if (postgres is not null)
        {
            if (postgres.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected)
                return (StatusCodes.Status409Conflict, "The request conflicted with a concurrent update.", null);
            if (postgres.SqlState is PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation)
                return (StatusCodes.Status409Conflict, "The request conflicts with existing data.", null);
            if (postgres.SqlState is PostgresErrorCodes.CheckViolation or PostgresErrorCodes.NotNullViolation or
                PostgresErrorCodes.NumericValueOutOfRange)
                return (StatusCodes.Status400BadRequest, "The submitted data is invalid.", null);
        }

        return (StatusCodes.Status500InternalServerError, "An unexpected server error occurred.", null);
    }
}
