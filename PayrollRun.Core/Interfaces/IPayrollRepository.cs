using PayrollRun.Core.Models;

namespace PayrollRun.Core.Interfaces;

public interface IPayrollRepository
{
    Task<PayrollRunSummary> RunPayrollAsync(int month, int year, CancellationToken cancellationToken = default);

    /// <returns>null if payroll has not been run for the month.</returns>
    Task<PayrollRunResult?> GetPayrollRunAsync(int month, int year, int pageNumber, int pageSize, CancellationToken cancellationToken = default);

    Task<Payslip?> GetPayslipAsync(int payrollRunId, int employeeId, CancellationToken cancellationToken = default);
}
