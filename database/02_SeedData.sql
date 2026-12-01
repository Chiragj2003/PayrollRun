-- 02_SeedData.sql : demo data (safe to re-run, existing rows are skipped)
-- Attendance is created for the current and previous month.
--   EMP001 Ravi  - brief example (30,000 basic, 24 of 26 days)
--   EMP005 Karan - 0 days present this month
--   EMP006 Ananya - joined this month
--   EMP007 Rohit - inactive
SET NOCOUNT ON;
GO

USE PayrollDb;
GO

DECLARE @CurrentMonthStart  DATE = DATEFROMPARTS(YEAR(GETDATE()), MONTH(GETDATE()), 1);
DECLARE @PreviousMonthStart DATE = DATEADD(MONTH, -1, @CurrentMonthStart);

/* ---- Departments ---------------------------------------------------------- */
INSERT INTO dbo.Department (Name)
SELECT v.Name
FROM (VALUES (N'Engineering'), (N'Human Resources'), (N'Finance')) AS v (Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Department d WHERE d.Name = v.Name);

/* ---- Employees ------------------------------------------------------------ */
INSERT INTO dbo.Employee (EmployeeCode, FullName, DepartmentId, Designation, BasicSalary, DateOfJoining, IsActive)
SELECT v.Code, v.FullName, d.DepartmentId, v.Designation, v.BasicSalary, v.DateOfJoining, v.IsActive
FROM (VALUES
    ('EMP001', N'Ravi Sharma',  N'Engineering',     N'Software Engineer',        CAST(30000.00 AS DECIMAL(12,2)), CAST('2022-04-01' AS DATE), CAST(1 AS BIT)),
    ('EMP002', N'Priya Nair',   N'Engineering',     N'Senior Software Engineer', 55000.00, CAST('2020-07-15' AS DATE), 1),
    ('EMP003', N'Arjun Mehta',  N'Engineering',     N'QA Engineer',              28000.00, CAST('2023-01-09' AS DATE), 1),
    ('EMP004', N'Sneha Iyer',   N'Human Resources', N'HR Manager',               48000.00, CAST('2019-11-04' AS DATE), 1),
    ('EMP005', N'Karan Verma',  N'Human Resources', N'HR Executive',             22000.00, CAST('2024-02-19' AS DATE), 1),
    ('EMP006', N'Ananya Gupta', N'Finance',         N'Accountant',               35000.00, DATEADD(DAY, 9, @CurrentMonthStart), 1),
    ('EMP007', N'Rohit Das',    N'Finance',         N'Finance Analyst',          40000.00, CAST('2021-06-01' AS DATE), 0)
) AS v (Code, FullName, Department, Designation, BasicSalary, DateOfJoining, IsActive)
JOIN dbo.Department d ON d.Name = v.Department
WHERE NOT EXISTS (SELECT 1 FROM dbo.Employee e WHERE e.EmployeeCode = v.Code);

/* ---- Attendance ----------------------------------------------------------- */
-- MonthsBack: 0 = current month, 1 = previous month
INSERT INTO dbo.Attendance (EmployeeId, [Year], [Month], WorkingDays, DaysPresent)
SELECT e.EmployeeId, YEAR(p.MonthStart), MONTH(p.MonthStart), v.WorkingDays, v.DaysPresent
FROM (VALUES
    -- Current month
    ('EMP001', 0, 26, 24),
    ('EMP002', 0, 26, 26),
    ('EMP003', 0, 26, 22),
    ('EMP004', 0, 26, 25),
    ('EMP005', 0, 26,  0),
    ('EMP006', 0, 26, 17),
    -- Previous month
    ('EMP001', 1, 25, 25),
    ('EMP002', 1, 25, 23),
    ('EMP003', 1, 25, 25),
    ('EMP004', 1, 25, 24),
    ('EMP005', 1, 25, 20)
) AS v (Code, MonthsBack, WorkingDays, DaysPresent)
JOIN dbo.Employee e ON e.EmployeeCode = v.Code
CROSS APPLY (SELECT DATEADD(MONTH, -v.MonthsBack, @CurrentMonthStart) AS MonthStart) AS p
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.Attendance a
    WHERE a.EmployeeId = e.EmployeeId
      AND a.[Year]  = YEAR(p.MonthStart)
      AND a.[Month] = MONTH(p.MonthStart));

PRINT CONCAT('Seed data ready. Attendance loaded for ',
             FORMAT(@PreviousMonthStart, 'MMM yyyy'), ' and ', FORMAT(@CurrentMonthStart, 'MMM yyyy'), '.');
GO
