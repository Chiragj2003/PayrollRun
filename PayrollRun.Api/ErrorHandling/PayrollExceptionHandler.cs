using Microsoft.AspNetCore.Diagnostics;
using PayrollRun.Core.Exceptions;

namespace PayrollRun.Api.ErrorHandling;

/// <summary>
/// Turns business exceptions from the Core layer into HTTP responses.
/// </summary>
// Doing this once, here, keeps controllers free of try/catch blocks and makes
// sure the same error always produces the same status code, whichever endpoint
// it comes from.
public sealed class PayrollExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<PayrollExceptionHandler> logger) : IExceptionHandler
{
    // Non-standard but widely used code for "client closed the request".
    private const int ClientClosedRequest = 499;

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // The browser went away (tab closed, request aborted). Nobody is listening,
        // so there is nothing to report and it isn't a server error worth alerting on.
        if (httpContext.RequestAborted.IsCancellationRequested)
        {
            httpContext.Response.StatusCode = ClientClosedRequest;
            return true;
        }

        // Unexpected errors (SQL down, bugs...) are not handled here: returning false
        // lets the built-in handler log the full exception and return a generic 500,
        // so stack traces and SQL details are never shown to the user.
        if (exception is not PayrollException payrollException)
            return false;

        var (statusCode, title) = payrollException switch
        {
            PayrollValidationException => (StatusCodes.Status400BadRequest, "Invalid request"),
            PayrollAlreadyExistsException => (StatusCodes.Status409Conflict, "Payroll already exists"),
            PayrollRunFinalisedException => (StatusCodes.Status409Conflict, "Payroll run is finalised"),
            // 422: the request is well-formed, but the data doesn't allow it yet
            // (e.g. missing attendance). Different from 400, which means "you sent garbage".
            PayrollCannotRunException => (StatusCodes.Status422UnprocessableEntity, "Payroll cannot be run"),
            _ => (StatusCodes.Status400BadRequest, "Request could not be processed")
        };

        // An expected business outcome, not a fault: log it, but not as an error.
        logger.LogInformation("Request rejected with {StatusCode}: {Message}", statusCode, exception.Message);

        httpContext.Response.StatusCode = statusCode;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails =
            {
                Status = statusCode,
                Title = title,
                // Safe to show: these messages are written by us (in C# or in the
                // stored procedures' THROW), never raw SQL Server text.
                Detail = exception.Message
            }
        });
    }
}
