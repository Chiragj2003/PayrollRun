namespace PayrollRun.Core.Models;

/// <summary>Run summary (totals) plus one line per employee.</summary>
public sealed record PayrollRunResult(PayrollRunSummary Summary, IReadOnlyList<PayrollLine> Lines);
