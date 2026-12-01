using PayrollRun.Core.Models;

namespace PayrollRun.Core.Interfaces;

public interface IEmployeeService
{
    Task<IReadOnlyList<Employee>> GetAllAsync(CancellationToken cancellationToken = default);
}
