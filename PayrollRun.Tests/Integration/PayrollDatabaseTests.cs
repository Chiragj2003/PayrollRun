using Dapper;
using Microsoft.Data.SqlClient;
using PayrollRun.Core.Calculation;
using PayrollRun.Core.Exceptions;
using PayrollRun.Core.Models;
using PayrollRun.Data;
using PayrollRun.Data.Repositories;

namespace PayrollRun.Tests.Integration;

/// <summary>
/// Runs the real stored procedures, triggers and Dapper repository against a
/// throwaway database. Needs SQL Server LocalDB (skip with: dotnet test --filter Category!=Integration).
/// </summary>
// Each test uses its own month so tests don't depend on each other's order:
// payroll runs are permanent, so a month can only be "used" once.
[Trait("Category", "Integration")]
public sealed class PayrollDatabaseTests(PayrollDatabaseFixture database) : IClassFixture<PayrollDatabaseFixture>
{
    private readonly PayrollRepository _repository = new(new SqlConnectionFactory(database.ConnectionString));

    [Fact]
    public async Task RunPayroll_SeededCurrentMonth_MatchesBriefExampleAndCSharpCalculator()
    {
        var today = DateTime.Today; // the seed script loads attendance for the current month

        var summary = await _repository.RunPayrollAsync(today.Month, today.Year);
        var run = await _repository.GetPayrollRunAsync(today.Month, today.Year, 1, 100);

        Assert.Equal("Finalised", summary.Status);
        Assert.Equal(6, summary.EmployeeCount);                      // 6 active employees
        Assert.NotNull(run);
        Assert.DoesNotContain(run.Lines.Items, l => l.EmployeeCode == "EMP007"); // inactive, excluded

        var ravi = Assert.Single(run.Lines.Items, l => l.EmployeeCode == "EMP001");
        Assert.Equal(27692m, ravi.GrossPay);
        Assert.Equal(23892m, ravi.NetPay);

        var karan = Assert.Single(run.Lines.Items, l => l.EmployeeCode == "EMP005"); // 0 days present
        Assert.Equal(0m, karan.NetPay);
        Assert.NotNull(karan.Remarks);

        // The stored procedure (source of truth) and the C# calculator must agree on every line.
        AssertEveryLineMatchesCalculator(run);
        Assert.Equal(run.Lines.Items.Sum(l => l.NetPay), summary.TotalNetPay);
    }

    [Fact]
    public async Task RunPayroll_SameMonthTwice_SecondAttemptThrowsAlreadyExists()
    {
        await AddAttendanceForActiveEmployeesAsync(2030, 2);
        await _repository.RunPayrollAsync(2, 2030);

        await Assert.ThrowsAsync<PayrollAlreadyExistsException>(() => _repository.RunPayrollAsync(2, 2030));
    }

    [Fact]
    public async Task RunPayroll_ConcurrentRequestsForSameMonth_ExactlyOneSucceeds()
    {
        // Simulates several HR users clicking "Run" at the same moment. The procedure's
        // UPDLOCK/HOLDLOCK (and the UNIQUE constraint behind it) must let only one through.
        await AddAttendanceForActiveEmployeesAsync(2030, 4);

        var attempts = await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ =>
        {
            try
            {
                await _repository.RunPayrollAsync(4, 2030);
                return true;
            }
            catch (PayrollAlreadyExistsException)
            {
                return false; // the expected outcome for the losers; anything else fails the test
            }
        }));

        Assert.Equal(1, attempts.Count(succeeded => succeeded));
        var run = await _repository.GetPayrollRunAsync(4, 2030, 1, 100);
        Assert.Equal(6, run!.Summary.EmployeeCount); // one complete run, no duplicate lines
    }

    [Fact]
    public async Task RunPayroll_MissingAttendance_ThrowsAndSavesNothing()
    {
        // No attendance exists for this month at all.
        var error = await Assert.ThrowsAsync<PayrollCannotRunException>(() => _repository.RunPayrollAsync(1, 2099));

        Assert.Contains("EMP001", error.Message);                     // tells HR exactly who is missing
        Assert.Null(await _repository.GetPayrollRunAsync(1, 2099, 1, 20)); // transaction rolled back
    }

    [Fact]
    public async Task FinalisedRun_CannotBeUpdatedOrDeleted()
    {
        await AddAttendanceForActiveEmployeesAsync(2030, 3);
        var summary = await _repository.RunPayrollAsync(3, 2030);

        await using var connection = new SqlConnection(database.ConnectionString);
        string[] tamperingAttempts =
        [
            "UPDATE dbo.PayrollRunDetail SET NetPay = 999999 WHERE PayrollRunId = @Id",
            "DELETE FROM dbo.PayrollRunDetail WHERE PayrollRunId = @Id",
            "UPDATE dbo.PayrollRun SET [Month] = 9 WHERE PayrollRunId = @Id",
        ];

        foreach (var sql in tamperingAttempts)
        {
            var error = await Assert.ThrowsAsync<SqlException>(() => connection.ExecuteAsync(sql, new { Id = summary.PayrollRunId }));
            Assert.Equal(50004, error.Number); // raised by the immutability triggers
        }

        var after = await _repository.GetPayrollRunAsync(3, 2030, 1, 100);
        Assert.Equal(summary.TotalNetPay, after!.Summary.TotalNetPay); // nothing changed
    }

    [Fact]
    public async Task Attendance_DaysPresentAboveWorkingDays_IsRejectedByDatabase()
    {
        await using var connection = new SqlConnection(database.ConnectionString);

        var error = await Assert.ThrowsAsync<SqlException>(() => connection.ExecuteAsync("""
            INSERT INTO dbo.Attendance (EmployeeId, [Year], [Month], WorkingDays, DaysPresent)
            VALUES (1, 2031, 1, 20, 25)
            """));

        Assert.Equal(547, error.Number); // CHECK constraint violation
    }

    [Fact]
    public async Task RunPayroll_GrossEndingInExactlyHalfARupee_StoredProcedureRoundsLikeCSharp()
    {
        // 30,001 basic, 1 of 2 days = 15,000.5 exactly: the case where SQL Server's
        // rounding and .NET's default rounding would disagree.
        await AddAttendanceForActiveEmployeesAsync(2030, 5);
        await using (var connection = new SqlConnection(database.ConnectionString))
        {
            await connection.ExecuteAsync("""
                INSERT INTO dbo.Employee (EmployeeCode, FullName, DepartmentId, Designation, BasicSalary, DateOfJoining)
                VALUES ('EMP900', N'Rounding Test', 1, N'Intern', 30001.00, '2030-05-01');
                INSERT INTO dbo.Attendance (EmployeeId, [Year], [Month], WorkingDays, DaysPresent)
                VALUES (SCOPE_IDENTITY(), 2030, 5, 2, 1);
                """);
        }

        await _repository.RunPayrollAsync(5, 2030);
        var run = await _repository.GetPayrollRunAsync(5, 2030, 1, 100);

        var line = Assert.Single(run!.Lines.Items, l => l.EmployeeCode == "EMP900");
        Assert.Equal(15001m, line.GrossPay);
        AssertEveryLineMatchesCalculator(run);
    }

    [Fact]
    public async Task GetPayslip_UnknownEmployeeOrRun_ReturnsNull()
    {
        Assert.Null(await _repository.GetPayslipAsync(999_999, 1));
        Assert.Null(await _repository.GetPayslipAsync(1, 999_999));
    }

    // ---- helpers ----------------------------------------------------------------

    private static void AssertEveryLineMatchesCalculator(PayrollRunResult run)
    {
        foreach (var line in run.Lines.Items)
        {
            var expected = PayrollCalculator.Calculate(line.BasicSalary, line.WorkingDays, line.DaysPresent);
            Assert.Equal(expected.GrossPay, line.GrossPay);
            Assert.Equal(expected.PFDeduction, line.PFDeduction);
            Assert.Equal(expected.ProfessionalTax, line.ProfessionalTax);
            Assert.Equal(expected.NetPay, line.NetPay);
            Assert.Equal(expected.IsNetPayFloored, line.Remarks is not null);
        }
    }

    /// <summary>Gives every employee who should be paid that month an attendance row.</summary>
    private async Task AddAttendanceForActiveEmployeesAsync(int year, int month)
    {
        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.ExecuteAsync("""
            INSERT INTO dbo.Attendance (EmployeeId, [Year], [Month], WorkingDays, DaysPresent)
            SELECT EmployeeId, @Year, @Month, 26, 26 - (EmployeeId % 4)   -- a few different attendance figures
            FROM dbo.Employee
            WHERE IsActive = 1 AND DateOfJoining <= EOMONTH(DATEFROMPARTS(@Year, @Month, 1));
            """, new { Year = year, Month = month });
    }
}
