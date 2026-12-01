using PayrollRun.Core.Exceptions;
using PayrollRun.Core.Interfaces;
using PayrollRun.Core.Models;

namespace PayrollRun.Core.Services;

public sealed class PayrollService(IPayrollRepository payrollRepository) : IPayrollService
{
    // Same limits as the stored procedures and the database CHECK constraints.
    public const int MinYear = 2000;
    public const int MaxYear = 2100;

    public async Task<PayrollRunSummary> RunPayrollAsync(int month, int year, CancellationToken cancellationToken = default)
    {
        // Validated here (quick error, no database call) and again in the stored procedure.
        ValidatePeriod(month, year);
        return await payrollRepository.RunPayrollAsync(month, year, cancellationToken);
    }

    public async Task<PayrollRunResult?> GetPayrollRunAsync(int month, int year, CancellationToken cancellationToken = default)
    {
        ValidatePeriod(month, year);
        return await payrollRepository.GetPayrollRunAsync(month, year, cancellationToken);
    }

    public async Task<Payslip?> GetPayslipAsync(int payrollRunId, int employeeId, CancellationToken cancellationToken = default)
    {
        if (payrollRunId < 1)
            throw new PayrollValidationException("Payroll run id must be a positive number.");
        if (employeeId < 1)
            throw new PayrollValidationException("Employee id must be a positive number.");

        return await payrollRepository.GetPayslipAsync(payrollRunId, employeeId, cancellationToken);
    }

    private static void ValidatePeriod(int month, int year)
    {
        if (month is < 1 or > 12)
            throw new PayrollValidationException("Month must be between 1 and 12.");
        if (year is < MinYear or > MaxYear)
            throw new PayrollValidationException($"Year must be between {MinYear} and {MaxYear}.");
    }
}
