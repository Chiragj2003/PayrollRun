using PayrollRun.Core.Calculation;

namespace PayrollRun.Tests;

// Fast unit tests for the pay rules (no database). They follow Arrange / Act / Assert.
public sealed class PayrollCalculatorTests
{
    [Fact]
    public void Calculate_BriefExample_MatchesExpectedAmounts()
    {
        // The worked example from the brief: Ravi Sharma, 30,000 basic, 24 of 26 days.
        var result = PayrollCalculator.Calculate(basicSalary: 30000m, workingDays: 26, daysPresent: 24);

        Assert.Equal(27692m, result.GrossPay);         // 30,000 / 26 x 24 = 27,692.31 -> 27,692
        Assert.Equal(3600m, result.PFDeduction);       // 12% of 30,000
        Assert.Equal(200m, result.ProfessionalTax);
        Assert.Equal(23892m, result.NetPay);           // 27,692 - 3,600 - 200
        Assert.False(result.IsNetPayFloored);
    }

    [Fact]
    public void Calculate_FullAttendance_GrossEqualsBasic()
    {
        var result = PayrollCalculator.Calculate(55000m, 26, 26);

        Assert.Equal(55000m, result.GrossPay);
        Assert.Equal(6600m, result.PFDeduction);
        Assert.Equal(48200m, result.NetPay);
    }

    [Fact]
    public void Calculate_ZeroDaysPresent_NetPayIsFlooredAtZeroAndFlagged()
    {
        // Gross is 0 but PF (12% of basic) and PT still apply, so raw net would be -2,840.
        var result = PayrollCalculator.Calculate(22000m, 26, 0);

        Assert.Equal(0m, result.GrossPay);
        Assert.Equal(2640m, result.PFDeduction);       // deductions are still shown on the payslip
        Assert.Equal(0m, result.NetPay);               // but we never pay a negative salary
        Assert.True(result.IsNetPayFloored);
    }

    [Fact]
    public void Calculate_LowAttendance_DeductionsExceedGross_NetPayIsFloored()
    {
        // 1 day: gross 1,154 < deductions 3,800
        var result = PayrollCalculator.Calculate(30000m, 26, 1);

        Assert.Equal(1154m, result.GrossPay);
        Assert.Equal(0m, result.NetPay);
        Assert.True(result.IsNetPayFloored);
    }

    [Fact]
    public void Calculate_DeductionsExactlyEqualGross_NetIsZeroButNotFlagged()
    {
        // Boundary: 5,000 basic, 25 days -> 200/day; 4 days = 800 = PF 600 + PT 200.
        var result = PayrollCalculator.Calculate(5000m, 25, 4);

        Assert.Equal(800m, result.GrossPay);
        Assert.Equal(0m, result.NetPay);
        Assert.False(result.IsNetPayFloored); // exactly zero is a real result, not a shortfall
    }

    [Fact]
    public void Calculate_GrossEndingInExactlyHalfARupee_RoundsUpLikeSqlServer()
    {
        // 30,001 x 1 / 2 = 15,000.5 exactly. SQL ROUND gives 15,001; .NET's default
        // banker's rounding would give 15,000. The calculator must match SQL.
        var result = PayrollCalculator.Calculate(30001m, 2, 1);

        Assert.Equal(15001m, result.GrossPay);
    }

    [Theory]
    [InlineData(30000, 26, 24)]
    [InlineData(48000, 26, 25)]
    [InlineData(28000, 26, 22)]
    [InlineData(35000, 26, 17)]
    [InlineData(12345.67, 23, 19)]
    public void Calculate_WhenNotFloored_NetEqualsGrossMinusDeductionsExactly(decimal basic, int workingDays, int daysPresent)
    {
        // The payslip must always add up: Gross - PF - PT = Net.
        var result = PayrollCalculator.Calculate(basic, workingDays, daysPresent);

        Assert.Equal(result.GrossPay - result.PFDeduction - result.ProfessionalTax, result.NetPay);
    }

    [Theory]
    [InlineData(0, 26, 10)]        // no salary
    [InlineData(-1000, 26, 10)]    // negative salary
    [InlineData(30000, 0, 0)]      // 0 working days would divide by zero
    [InlineData(30000, 26, 27)]    // more days present than working days
    [InlineData(30000, 26, -1)]    // negative days
    public void Calculate_InvalidInput_Throws(decimal basic, int workingDays, int daysPresent)
    {
        // Bad data must fail loudly, never produce a "plausible" wrong salary.
        Assert.Throws<ArgumentOutOfRangeException>(() => PayrollCalculator.Calculate(basic, workingDays, daysPresent));
    }
}
