# PayrollRun – Employee Payroll Run Module

Monthly payroll module: HR selects a month, runs the payroll, views the results in a table and can open a printable payslip for each employee. A finalised payroll run cannot be edited or deleted.

Tech: ASP.NET Core MVC + Web API (.NET 10), Dapper + ADO.NET, SQL Server stored procedures, Razor + jQuery, xUnit.

Bonus items included: 409 Conflict for an existing run, unit tests for net pay, pagination on GET /api/payroll, printable payslip.

## 1. How to set up and run the project locally

Prerequisites: .NET 10 SDK, SQL Server LocalDB (comes with Visual Studio) and sqlcmd.

1. Clone the repository and open a terminal in the project folder.
2. Create the database and seed data (safe to run more than once):
   ```
   powershell -ExecutionPolicy Bypass -File .\database\setup.ps1
   ```
3. Run the application:
   ```
   dotnet run --project PayrollRun.Api
   ```
   or open `PayrollRun.slnx` in Visual Studio and press Run.
4. Open http://localhost:5103 (Swagger: http://localhost:5103/swagger).
5. Run the tests:
   ```
   dotnet test
   ```
   The integration tests create and delete their own test database on LocalDB. To run only the unit tests: `dotnet test --filter "Category!=Integration"`.

## 2. Database setup

Connection string (`PayrollRun.Api/appsettings.json`, key `ConnectionStrings:PayrollDb`):

```
Server=(localdb)\MSSQLLocalDB;Database=PayrollDb;Integrated Security=true;TrustServerCertificate=true
```

It uses Windows authentication, so there is no password in the code. For a different server, set the environment variable `ConnectionStrings__PayrollDb` instead of editing the file.

Scripts (run in this order; `setup.ps1` does it automatically, or run them in SSMS):

| Script | Purpose |
|---|---|
| `database/01_Schema.sql` | Creates `PayrollDb`, tables, foreign keys, constraints, indexes and the triggers that block changes to a finalised run |
| `database/02_SeedData.sql` | 7 employees in 3 departments, attendance for the current and previous month |
| `database/03_StoredProcedures.sql` | `usp_RunPayroll(@Month, @Year)`, `usp_GetPayrollRun`, `usp_GetPayslip`, `usp_GetEmployees` |

To start again with clean data:

```
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -Q "ALTER DATABASE PayrollDb SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE PayrollDb;"
powershell -ExecutionPolicy Bypass -File .\database\setup.ps1
```

## 3. Assumptions

- Amounts are rounded to whole rupees, as in the example in the brief (Gross ₹27,692, Net ₹23,892).
- PF is 12% of the full basic salary even if the employee was absent. If deductions are more than gross pay (e.g. 0 days present), net pay is set to 0 and a remark is saved for HR, because a negative salary cannot be paid.
- If attendance is missing for any employee, the run is not created (HTTP 422) and the message lists the employees. A finalised run cannot be corrected, so it should not be created with missing data.
- Days present can never be more than working days (enforced by a CHECK constraint).
- Running payroll finalises it immediately, since the brief has no separate "finalise" step.
- Working days are stored per employee per month in the Attendance table, in whole days.
- Employees included in a run: active employees who joined on or before the last day of the month, plus anyone who has attendance for that month (e.g. left mid-month).
- Employee name, department and basic salary are copied into the payroll detail when the run is created, so old payslips don't change if the employee record changes later.

## 4. What I did not complete / what I would add next

- Authentication and roles (only HR should run payroll), and storing who ran each payroll.
- Screens/APIs to manage employees and attendance (currently from the seed script), e.g. Excel import of attendance.
- A way to correct mistakes after finalising (adjustment in the next month or a reversal run), and a draft → review → finalise step.
- Database permissions so the app login can only execute stored procedures.
- Configurable rules: PF wage ceiling, state-wise professional tax, half days / loss of pay.
- API integration tests with WebApplicationFactory, CI pipeline and Docker.
