using PayrollRun.Core.Models;

namespace PayrollRun.Core.Interfaces;

public interface IPayrollService
{
    Task<PayrollRunSummary> RunPayrollAsync(int month, int year, CancellationToken cancellationToken = default);

    Task<PayrollRunResult?> GetPayrollRunAsync(int month, int year, int pageNumber, int pageSize, CancellationToken cancellationToken = default);

    Task<Payslip?> GetPayslipAsync(int payrollRunId, int employeeId, CancellationToken cancellationToken = default);
}
