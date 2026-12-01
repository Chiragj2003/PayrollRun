using System.Data;
using Dapper;
using PayrollRun.Core.Interfaces;
using PayrollRun.Core.Models;

namespace PayrollRun.Data.Repositories;

public sealed class EmployeeRepository(SqlConnectionFactory connectionFactory) : IEmployeeRepository
{
    public async Task<IReadOnlyList<Employee>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        // CommandDefinition lets us pass the CancellationToken through to SQL Server,
        // so a cancelled HTTP request also cancels its query.
        var employees = await connection.QueryAsync<Employee>(new CommandDefinition(
            "dbo.usp_GetEmployees",
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken));

        // Dapper already buffered the rows into a List; AsList() returns it without copying.
        return employees.AsList();
    }
}
