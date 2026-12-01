using Microsoft.AspNetCore.Diagnostics;
using PayrollRun.Core.Exceptions;

namespace PayrollRun.Api.ErrorHandling;

/// <summary>Turns business exceptions into HTTP responses (ProblemDetails JSON).</summary>
public sealed class PayrollExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<PayrollExceptionHandler> logger) : IExceptionHandler
{
    private const int ClientClosedRequest = 499;

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // Browser already disconnected - nothing to send back.
        if (httpContext.RequestAborted.IsCancellationRequested)
        {
            httpContext.Response.StatusCode = ClientClosedRequest;
            return true;
        }

        // Unexpected errors go to the default handler: logged, and a generic 500 is returned.
        if (exception is not PayrollException payrollException)
            return false;

        var (statusCode, title) = payrollException switch
        {
            PayrollValidationException => (StatusCodes.Status400BadRequest, "Invalid request"),
            PayrollAlreadyExistsException => (StatusCodes.Status400BadRequest, "Payroll already exists"),
            PayrollRunFinalisedException => (StatusCodes.Status400BadRequest, "Payroll run is finalised"),
            // Valid request, but the data isn't ready (e.g. missing attendance)
            PayrollCannotRunException => (StatusCodes.Status422UnprocessableEntity, "Payroll cannot be run"),
            _ => (StatusCodes.Status400BadRequest, "Request could not be processed")
        };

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
                Detail = exception.Message   // our own message from C# or the stored procedure
            }
        });
    }
}
