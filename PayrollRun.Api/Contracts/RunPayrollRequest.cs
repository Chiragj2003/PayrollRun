namespace PayrollRun.Api.Contracts;

/// <summary>Body of POST /api/payroll/run.</summary>
// Range checks are not repeated here with [Range] attributes: the service owns the
// rules (one place to change them). A missing field becomes 0 and is rejected by
// the service with a clear message; a non-number (e.g. "abc") is rejected
// automatically with 400 by [ApiController] model validation.
public sealed record RunPayrollRequest(int Month, int Year);
