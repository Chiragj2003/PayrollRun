using Microsoft.AspNetCore.Mvc;
using PayrollRun.Api.Contracts;
using PayrollRun.Core.Interfaces;
using PayrollRun.Core.Models;

namespace PayrollRun.Api.Controllers;

// Errors thrown by the service are turned into HTTP responses in PayrollExceptionHandler,
// so there is no try/catch here.
[ApiController]
[Route("api/payroll")]
[Produces("application/json")]
public sealed class PayrollController(IPayrollService payrollService, ILogger<PayrollController> logger) : ControllerBase
{
    /// <summary>Runs and finalises payroll for a month.</summary>
    [HttpPost("run")]
    [ProducesResponseType<PayrollRunSummary>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PayrollRunSummary>> Run(RunPayrollRequest request, CancellationToken cancellationToken)
    {
        var summary = await payrollService.RunPayrollAsync(request.Month, request.Year, cancellationToken);

        logger.LogInformation("Payroll run {PayrollRunId} finalised for {Month}/{Year}: {EmployeeCount} employees, net {TotalNetPay}",
            summary.PayrollRunId, summary.Month, summary.Year, summary.EmployeeCount, summary.TotalNetPay);

        // 201 Created + Location header pointing to the saved run
        return CreatedAtAction(nameof(GetByPeriod), new { month = summary.Month, year = summary.Year }, summary);
    }

    /// <summary>Returns the saved payroll run for a month.</summary>
    [HttpGet("{month:int}/{year:int}")]
    [ProducesResponseType<PayrollRunResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PayrollRunResult>> GetByPeriod(int month, int year, CancellationToken cancellationToken)
    {
        var result = await payrollService.GetPayrollRunAsync(month, year, cancellationToken);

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
