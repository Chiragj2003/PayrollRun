using Microsoft.AspNetCore.Mvc;
using PayrollRun.Api.Models;
using PayrollRun.Core.Interfaces;
using PayrollRun.Core.Services;

namespace PayrollRun.Api.Controllers;

// MVC controller: returns HTML pages (Razor views), not JSON.
// The payroll page loads its data from the API controllers with jQuery;
// the payslip page is rendered completely on the server.
[ApiExplorerSettings(IgnoreApi = true)] // pages, not API endpoints: keep them out of Swagger
public sealed class HomeController(IPayrollService payrollService) : Controller
{
    /// <summary>The HR payroll page. Optional ?month=&amp;year= pre-selects a month.</summary>
    [HttpGet("")]
    public IActionResult Index(int? month, int? year)
    {
        var today = DateTime.Today;

        // Ignore out-of-range values from the URL instead of failing the page.
        int selectedMonth = month is >= 1 and <= 12 ? month.Value : today.Month;
        int selectedYear = year is >= PayrollService.MinYear and <= PayrollService.MaxYear ? year.Value : today.Year;

        // Year dropdown: next year back to five years ago, plus the selected year if it is outside that range.
        var years = Enumerable.Range(today.Year - 5, 7).Append(selectedYear).Distinct().OrderDescending().ToList();

        return View(new PayrollPageViewModel(selectedMonth, selectedYear, years));
    }

    /// <summary>Printable payslip for one employee in one payroll run.</summary>
    // :min(1) means ids below 1 never reach the action (they simply don't match the route -> 404).
    [HttpGet("payslip/{runId:int:min(1)}/{employeeId:int:min(1)}")]
    public async Task<IActionResult> Payslip(int runId, int employeeId, CancellationToken cancellationToken)
    {
        var payslip = await payrollService.GetPayslipAsync(runId, employeeId, cancellationToken);

        if (payslip is null)
            Response.StatusCode = StatusCodes.Status404NotFound; // the view shows a "not found" message

        return View(payslip);
    }
}
