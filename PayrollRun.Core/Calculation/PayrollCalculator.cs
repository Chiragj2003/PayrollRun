namespace PayrollRun.Core.Calculation;

public readonly record struct PayCalculation(
    decimal GrossPay,
    decimal PFDeduction,
    decimal ProfessionalTax,
    decimal NetPay,
    bool IsNetPayFloored);

/// <summary>
/// Payroll rules in C#. Same formula as usp_RunPayroll (which does the real run);
/// kept here so the rules can be unit tested.
/// </summary>
public static class PayrollCalculator
{
    public const decimal PfRate = 0.12m;
    public const decimal ProfessionalTaxAmount = 200.00m;

    public static PayCalculation Calculate(decimal basicSalary, int workingDays, int daysPresent)
    {
        if (basicSalary <= 0)
            throw new ArgumentOutOfRangeException(nameof(basicSalary), basicSalary, "Basic salary must be greater than zero.");
        if (workingDays <= 0)
            throw new ArgumentOutOfRangeException(nameof(workingDays), workingDays, "Working days must be greater than zero.");
        if (daysPresent < 0 || daysPresent > workingDays)
            throw new ArgumentOutOfRangeException(nameof(daysPresent), daysPresent, "Days present must be between 0 and working days.");

        // Round to whole rupees. AwayFromZero matches SQL Server's ROUND (x.5 -> up).
        decimal grossPay = Math.Round(basicSalary * daysPresent / workingDays, 0, MidpointRounding.AwayFromZero);
        decimal pfDeduction = Math.Round(basicSalary * PfRate, 0, MidpointRounding.AwayFromZero);

        decimal rawNetPay = grossPay - pfDeduction - ProfessionalTaxAmount;

        // Can't pay a negative salary (e.g. 0 days present)
        bool isFloored = rawNetPay < 0;
        return new PayCalculation(grossPay, pfDeduction, ProfessionalTaxAmount, isFloored ? 0m : rawNetPay, isFloored);
    }
}
