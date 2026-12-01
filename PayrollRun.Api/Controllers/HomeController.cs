using Microsoft.AspNetCore.Mvc;
using PayrollRun.Api.Models;
using PayrollRun.Core.Services;

namespace PayrollRun.Api.Controllers;

// MVC controller: returns the HR page (Razor view). The page then loads data
// from the API controllers with jQuery.
[ApiExplorerSettings(IgnoreApi = true)] // a page, not an API endpoint - keep it out of Swagger
public sealed class HomeController : Controller
{
    /// <summary>The payroll page. Optional ?month=&amp;year= pre-selects a month.</summary>
    [HttpGet("")]
    public IActionResult Index(int? month, int? year)
    {
        var today = DateTime.Today;

        int selectedMonth = month is >= 1 and <= 12 ? month.Value : today.Month;
        int selectedYear = year is >= PayrollService.MinYear and <= PayrollService.MaxYear ? year.Value : today.Year;

        // Next year back to five years ago (plus the selected year if it's outside that range)
        var years = Enumerable.Range(today.Year - 5, 7).Append(selectedYear).Distinct().OrderDescending().ToList();

        return View(new PayrollPageViewModel(selectedMonth, selectedYear, years));
    }
}
