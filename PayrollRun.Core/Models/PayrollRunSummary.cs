namespace PayrollRun.Core.Models;

/// <summary>Payroll run header with totals for all employees.</summary>
public sealed class PayrollRunSummary
{
    public int PayrollRunId { get; init; }
    public int Month { get; init; }
    public int Year { get; init; }
    public string Status { get; init; } = "";
    public DateTimeOffset RunAt { get; init; }
    public DateTimeOffset? FinalisedAt { get; init; }
    public int EmployeeCount { get; init; }
    public decimal TotalGrossPay { get; init; }
    public decimal TotalPFDeduction { get; init; }
    public decimal TotalProfessionalTax { get; init; }
    public decimal TotalNetPay { get; init; }
}
