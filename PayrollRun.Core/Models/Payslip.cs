namespace PayrollRun.Core.Models;

public sealed class Payslip : PayrollLine
{
    public int PayrollRunId { get; init; }
    public int Month { get; init; }
    public int Year { get; init; }
    public string Status { get; init; } = "";
    public DateTimeOffset? FinalisedAt { get; init; }
}
