namespace PayrollRun.Core.Models;

/// <summary>One employee's line in a payroll run (values saved at run time).</summary>
public class PayrollLine
{
    public int EmployeeId { get; init; }
    public string EmployeeCode { get; init; } = "";
    public string Name { get; init; } = "";
    public string DepartmentName { get; init; } = "";
    public string Designation { get; init; } = "";
    public decimal BasicSalary { get; init; }
    public int WorkingDays { get; init; }
    public int DaysPresent { get; init; }
    public decimal GrossPay { get; init; }
    public decimal PFDeduction { get; init; }
    public decimal ProfessionalTax { get; init; }
    public decimal NetPay { get; init; }
    public string? Remarks { get; init; }
}
