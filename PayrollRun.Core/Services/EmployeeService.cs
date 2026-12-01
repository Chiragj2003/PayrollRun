using PayrollRun.Core.Interfaces;
using PayrollRun.Core.Models;

namespace PayrollRun.Core.Services;

public sealed class EmployeeService(IEmployeeRepository employeeRepository) : IEmployeeService
{
    public async Task<IReadOnlyList<Employee>> GetAllAsync(CancellationToken cancellationToken = default)
        => await employeeRepository.GetAllAsync(cancellationToken);
}
