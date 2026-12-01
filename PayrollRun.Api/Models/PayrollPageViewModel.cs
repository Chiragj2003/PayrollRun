namespace PayrollRun.Api.Models;

/// <summary>What the payroll page needs to draw its month/year pickers.</summary>
public sealed record PayrollPageViewModel(int Month, int Year, IReadOnlyList<int> Years);
