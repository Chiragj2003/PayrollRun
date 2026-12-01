namespace PayrollRun.Core.Models;

/// <summary>Run summary (totals for all employees) plus one page of lines.</summary>
public sealed record PayrollRunResult(PayrollRunSummary Summary, PagedResult<PayrollLine> Lines);
