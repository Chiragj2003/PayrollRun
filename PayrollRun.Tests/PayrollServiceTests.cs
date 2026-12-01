using PayrollRun.Core.Exceptions;
using PayrollRun.Core.Interfaces;
using PayrollRun.Core.Models;
using PayrollRun.Core.Services;

namespace PayrollRun.Tests;

// Unit tests for the service's validation. The repository is replaced by a tiny
// hand-written fake - possible only because the service depends on the
// IPayrollRepository interface, not on the Dapper class. No mocking library needed.
public sealed class PayrollServiceTests
{
    private readonly FakePayrollRepository _repository = new();
    private readonly PayrollService _service;

    public PayrollServiceTests() => _service = new PayrollService(_repository);

    [Theory]
    [InlineData(0, 2026)]
    [InlineData(13, 2026)]
    [InlineData(-1, 2026)]
    [InlineData(11, 1999)]
    [InlineData(11, 2101)]
    public async Task RunPayroll_InvalidPeriod_ThrowsValidationWithoutCallingDatabase(int month, int year)
    {
        await Assert.ThrowsAsync<PayrollValidationException>(() => _service.RunPayrollAsync(month, year));

        Assert.Equal(0, _repository.Calls); // rejected before any database round trip
    }

    [Fact]
    public async Task RunPayroll_ValidPeriod_CallsRepositoryAndReturnsSummary()
    {
        var summary = await _service.RunPayrollAsync(11, 2026);

        Assert.Equal(1, _repository.Calls);
        Assert.Equal(11, summary.Month);
        Assert.Equal(2026, summary.Year);
    }

    [Theory]
    [InlineData(0, 20)]     // page numbers start at 1
    [InlineData(1, 0)]      // empty pages make no sense
    [InlineData(1, 101)]    // above the cap
    public async Task GetPayrollRun_InvalidPaging_ThrowsValidation(int page, int pageSize)
    {
        await Assert.ThrowsAsync<PayrollValidationException>(() => _service.GetPayrollRunAsync(11, 2026, page, pageSize));

        Assert.Equal(0, _repository.Calls);
    }

    [Fact]
    public async Task GetPayrollRun_NoRunForMonth_ReturnsNull()
    {
        var result = await _service.GetPayrollRunAsync(11, 2026, 1, 20);

        Assert.Null(result); // the controller turns this into 404
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-5, 1)]
    public async Task GetPayslip_InvalidIds_ThrowsValidation(int runId, int employeeId)
    {
        await Assert.ThrowsAsync<PayrollValidationException>(() => _service.GetPayslipAsync(runId, employeeId));
    }

    [Theory]
    [InlineData(0, 20, 0)]
    [InlineData(6, 4, 2)]
    [InlineData(6, 6, 1)]
    [InlineData(7, 6, 2)]
    public void PagedResult_TotalPages_RoundsUp(int totalCount, int pageSize, int expectedPages)
    {
        var page = new PagedResult<int>([], 1, pageSize, totalCount);

        Assert.Equal(expectedPages, page.TotalPages);
    }

    private sealed class FakePayrollRepository : IPayrollRepository
    {
        public int Calls { get; private set; }

        public Task<PayrollRunSummary> RunPayrollAsync(int month, int year, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(new PayrollRunSummary { PayrollRunId = 1, Month = month, Year = year, Status = "Finalised" });
        }

        public Task<PayrollRunResult?> GetPayrollRunAsync(int month, int year, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult<PayrollRunResult?>(null);
        }

        public Task<Payslip?> GetPayslipAsync(int payrollRunId, int employeeId, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult<Payslip?>(null);
        }
    }
}
