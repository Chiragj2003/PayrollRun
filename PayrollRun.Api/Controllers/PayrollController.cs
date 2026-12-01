using Microsoft.AspNetCore.Mvc;
using PayrollRun.Api.Contracts;
using PayrollRun.Core.Interfaces;
using PayrollRun.Core.Models;
using PayrollRun.Core.Services;

namespace PayrollRun.Api.Controllers;

// Controllers stay thin: read the HTTP input, call the service, choose the status
// code. No business rules and no try/catch here - errors are turned into HTTP
// responses in one place, PayrollExceptionHandler.
[ApiController]
[Route("api/payroll")]
[Produces("application/json")]
public sealed class PayrollController(IPayrollService payrollService, ILogger<PayrollController> logger) : ControllerBase
{
    /// <summary>Runs and finalises payroll for a month.</summary>
    [HttpPost("run")]
    [ProducesResponseType<PayrollRunSummary>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PayrollRunSummary>> Run(RunPayrollRequest request, CancellationToken cancellationToken)
    {
        var summary = await payrollService.RunPayrollAsync(request.Month, request.Year, cancellationToken);

        // A simple audit trail of who-ran-what would go here once there is authentication.
        logger.LogInformation("Payroll run {PayrollRunId} finalised for {Month}/{Year}: {EmployeeCount} employees, net {TotalNetPay}",
            summary.PayrollRunId, summary.Month, summary.Year, summary.EmployeeCount, summary.TotalNetPay);

        // 201 Created + a Location header pointing at where the new run can be read.
        return CreatedAtAction(nameof(GetByPeriod), new { month = summary.Month, year = summary.Year }, summary);
    }

    /// <summary>Returns the saved run for a month, with one page of employee lines.</summary>
    [HttpGet("{month:int}/{year:int}")]
    [ProducesResponseType<PayrollRunResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PayrollRunResult>> GetByPeriod(
        int month,
        int year,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PayrollService.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        var result = await payrollService.GetPayrollRunAsync(month, year, page, pageSize, cancellationToken);

        return result is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, title: "Payroll not found",
                      detail: $"Payroll has not been run for {month:00}/{year} yet.")
            : Ok(result);
    }

    /// <summary>Returns one employee's payslip from a run.</summary>
    [HttpGet("{runId:int}/slip/{employeeId:int}")]
    [ProducesResponseType<Payslip>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Payslip>> GetPayslip(int runId, int employeeId, CancellationToken cancellationToken)
    {
        var payslip = await payrollService.GetPayslipAsync(runId, employeeId, cancellationToken);

        return payslip is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, title: "Payslip not found",
                      detail: $"No payslip for employee {employeeId} in payroll run {runId}.")
            : Ok(payslip);
    }
}
