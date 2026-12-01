using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using PayrollRun.Core.Exceptions;
using PayrollRun.Core.Interfaces;
using PayrollRun.Core.Models;

namespace PayrollRun.Data.Repositories;

// The repository only moves data: it calls stored procedures and maps results.
// No business rules live here (they are in the procedures and the service).
// All SQL is parameterised by Dapper, so user input can never be executed as SQL.
public sealed class PayrollRepository(SqlConnectionFactory connectionFactory) : IPayrollRepository
{
    // SQL Server's error numbers for a duplicate key (unique constraint / unique index).
    private const int UniqueConstraintViolation = 2627;
    private const int UniqueIndexViolation = 2601;

    public async Task<PayrollRunSummary> RunPayrollAsync(int month, int year, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

            // The procedure does the whole run in its own transaction and returns the summary row.
            return await connection.QuerySingleAsync<PayrollRunSummary>(new CommandDefinition(
                "dbo.usp_RunPayroll",
                new { Month = month, Year = year },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));
        }
        catch (SqlException ex) when (ex.Number is UniqueConstraintViolation or UniqueIndexViolation)
        {
            // Safety net: the procedure's lock should stop two simultaneous runs before
            // this, but if one ever slips through, the UNIQUE (Year, Month) constraint
            // rejects it and we still report a clean "already exists".
            throw new PayrollAlreadyExistsException("A payroll run already exists for this month.", ex);
        }
        catch (SqlException ex) when (SqlErrorTranslator.Translate(ex) is { } businessError)
        {
            throw businessError;
        }
    }

    public async Task<PayrollRunResult?> GetPayrollRunAsync(
        int month, int year, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

            // One round trip, two result sets: the summary, then one page of lines.
            await using var results = await connection.QueryMultipleAsync(new CommandDefinition(
                "dbo.usp_GetPayrollRun",
                new { Month = month, Year = year, PageNumber = pageNumber, PageSize = pageSize },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));

            var summary = await results.ReadSingleOrDefaultAsync<PayrollRunSummary>();
            if (summary is null)
                return null; // no run for this month -> controller returns 404

            var lines = (await results.ReadAsync<PayrollLine>()).AsList();

            // EmployeeCount (from the summary) is the total across all pages.
            return new PayrollRunResult(summary, new PagedResult<PayrollLine>(lines, pageNumber, pageSize, summary.EmployeeCount));
        }
        catch (SqlException ex) when (SqlErrorTranslator.Translate(ex) is { } businessError)
        {
            throw businessError;
        }
    }

    public async Task<Payslip?> GetPayslipAsync(int payrollRunId, int employeeId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<Payslip>(new CommandDefinition(
            "dbo.usp_GetPayslip",
            new { PayrollRunId = payrollRunId, EmployeeId = employeeId },
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken));
    }
}
