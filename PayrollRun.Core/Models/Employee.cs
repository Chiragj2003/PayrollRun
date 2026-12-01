namespace PayrollRun.Core.Models;

public sealed class Employee
{
    public int EmployeeId { get; init; }
    public string EmployeeCode { get; init; } = "";
    public string FullName { get; init; } = "";
    public int DepartmentId { get; init; }
    public string DepartmentName { get; init; } = "";
    public string Designation { get; init; } = "";
    public decimal BasicSalary { get; init; }
    public DateOnly DateOfJoining { get; init; }
    public bool IsActive { get; init; }
}
