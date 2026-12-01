-- 03_StoredProcedures.sql : views and stored procedures used by the API
--
-- Custom error numbers (mapped to HTTP status codes in the API):
--   50001 invalid input              -> 400
--   50002 payroll already exists     -> 409
--   50003 cannot run payroll         -> 422
--   50004 finalised run is read-only -> 409
SET NOCOUNT ON;
GO

USE PayrollDb;
GO

-- Run header + totals (totals are calculated from the detail rows, not stored)
CREATE OR ALTER VIEW dbo.vw_PayrollRunSummary
AS
SELECT
    r.PayrollRunId,
    r.[Month],
    r.[Year],
    r.Status,
    TODATETIMEOFFSET(r.RunAt, '+00:00')       AS RunAt,        -- stored in UTC
    TODATETIMEOFFSET(r.FinalisedAt, '+00:00') AS FinalisedAt,
    COUNT(d.PayrollRunDetailId)          AS EmployeeCount,
    ISNULL(SUM(d.GrossPay), 0)           AS TotalGrossPay,
    ISNULL(SUM(d.PFDeduction), 0)        AS TotalPFDeduction,
    ISNULL(SUM(d.ProfessionalTax), 0)    AS TotalProfessionalTax,
    ISNULL(SUM(d.NetPay), 0)             AS TotalNetPay
FROM dbo.PayrollRun r
LEFT JOIN dbo.PayrollRunDetail d ON d.PayrollRunId = r.PayrollRunId
GROUP BY r.PayrollRunId, r.[Month], r.[Year], r.Status, r.RunAt, r.FinalisedAt;
GO

-- GET /api/employees
CREATE OR ALTER PROCEDURE dbo.usp_GetEmployees
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        e.EmployeeId,
        e.EmployeeCode,
        e.FullName,
        e.DepartmentId,
        d.Name AS DepartmentName,
        e.Designation,
        e.BasicSalary,
        e.DateOfJoining,
        e.IsActive
    FROM dbo.Employee e
    JOIN dbo.Department d ON d.DepartmentId = e.DepartmentId
    ORDER BY e.EmployeeCode;
END;
GO

-- POST /api/payroll/run
-- Gross = Basic / WorkingDays * DaysPresent, PF = 12% of Basic, PT = 200, Net = Gross - PF - PT
CREATE OR ALTER PROCEDURE dbo.usp_RunPayroll
    @Month INT,
    @Year  INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;   -- any error rolls back the whole run

    DECLARE @PfRate          DECIMAL(5,4)  = 0.12;
    DECLARE @ProfessionalTax DECIMAL(12,2) = 200.00;

    DECLARE @Message NVARCHAR(2048);

    IF @Month IS NULL OR @Month NOT BETWEEN 1 AND 12
        THROW 50001, 'Month must be between 1 and 12.', 1;
    IF @Year IS NULL OR @Year NOT BETWEEN 2000 AND 2100
        THROW 50001, 'Year must be between 2000 and 2100.', 1;

    DECLARE @PeriodEnd   DATE         = EOMONTH(DATEFROMPARTS(@Year, @Month, 1));
    DECLARE @PeriodLabel NVARCHAR(20) = FORMAT(@PeriodEnd, 'MMMM yyyy', 'en-US');

    BEGIN TRY
        BEGIN TRANSACTION;

        -- UPDLOCK + HOLDLOCK: if two users run the same month at once, the second waits here
        IF EXISTS (SELECT 1
                   FROM dbo.PayrollRun WITH (UPDLOCK, HOLDLOCK)
                   WHERE [Year] = @Year AND [Month] = @Month)
        BEGIN
            SET @Message = CONCAT(N'Payroll for ', @PeriodLabel, N' has already been run and finalised.');
            THROW 50002, @Message, 1;
        END;

        -- Employees to pay: active and joined by month end, or anyone with attendance that month
        DECLARE @Eligible TABLE
        (
            EmployeeId     INT           NOT NULL PRIMARY KEY,
            EmployeeCode   VARCHAR(20)   NOT NULL,
            FullName       NVARCHAR(150) NOT NULL,
            DepartmentName NVARCHAR(100) NOT NULL,
            Designation    NVARCHAR(100) NOT NULL,
            BasicSalary    DECIMAL(12,2) NOT NULL,
            WorkingDays    TINYINT       NULL,     -- NULL = no attendance row
            DaysPresent    TINYINT       NULL
        );

        INSERT INTO @Eligible
            (EmployeeId, EmployeeCode, FullName, DepartmentName, Designation, BasicSalary, WorkingDays, DaysPresent)
        SELECT e.EmployeeId, e.EmployeeCode, e.FullName, d.Name, e.Designation, e.BasicSalary,
               a.WorkingDays, a.DaysPresent
        FROM dbo.Employee e
        JOIN dbo.Department d ON d.DepartmentId = e.DepartmentId
        LEFT JOIN dbo.Attendance a
               ON a.EmployeeId = e.EmployeeId
              AND a.[Year]     = @Year
              AND a.[Month]    = @Month
        WHERE a.AttendanceId IS NOT NULL
           OR (e.IsActive = 1 AND e.DateOfJoining <= @PeriodEnd);

        IF NOT EXISTS (SELECT 1 FROM @Eligible)
        BEGIN
            SET @Message = CONCAT(N'No employees are eligible for payroll in ', @PeriodLabel, N'.');
            THROW 50003, @Message, 1;
        END;

        -- Missing attendance: don't run (a finalised run can't be corrected later)
        DECLARE @MissingList NVARCHAR(MAX) =
        (
            SELECT STRING_AGG(CONCAT(FullName, N' (', EmployeeCode, N')'), N', ')
                       WITHIN GROUP (ORDER BY EmployeeCode)
            FROM @Eligible
            WHERE WorkingDays IS NULL
        );

        IF @MissingList IS NOT NULL
        BEGIN
            SET @Message = LEFT(CONCAT(N'Cannot run payroll for ', @PeriodLabel,
                                       N': attendance is missing for ', @MissingList, N'.'), 2048);
            THROW 50003, @Message, 1;
        END;

        INSERT INTO dbo.PayrollRun ([Year], [Month], Status) VALUES (@Year, @Month, 'Draft');
        DECLARE @PayrollRunId INT = SCOPE_IDENTITY();

        -- Multiply before dividing and round once, to whole rupees (brief: 27,692 / 23,892).
        -- Net can't go below 0 (e.g. 0 days present) - HR gets a remark instead.
        INSERT INTO dbo.PayrollRunDetail
            (PayrollRunId, EmployeeId, EmployeeCode, EmployeeName, DepartmentName, Designation,
             BasicSalary, WorkingDays, DaysPresent,
             GrossPay, PFDeduction, ProfessionalTax, NetPay, Remarks)
        SELECT
            @PayrollRunId, el.EmployeeId, el.EmployeeCode, el.FullName, el.DepartmentName, el.Designation,
            el.BasicSalary, el.WorkingDays, el.DaysPresent,
            calc.GrossPay,
            calc.PFDeduction,
            @ProfessionalTax,
            CASE WHEN net.RawNetPay < 0 THEN 0 ELSE net.RawNetPay END,
            CASE WHEN net.RawNetPay < 0
                 THEN CONCAT(N'Deductions of ', CAST(calc.PFDeduction + @ProfessionalTax AS DECIMAL(12,0)),
                             N' exceed gross pay of ', CAST(calc.GrossPay AS DECIMAL(12,0)),
                             N'; net pay set to 0. Please review.')
            END
        FROM @Eligible el
        CROSS APPLY (SELECT
                        ROUND(el.BasicSalary * el.DaysPresent / el.WorkingDays, 0) AS GrossPay,
                        ROUND(el.BasicSalary * @PfRate, 0)                         AS PFDeduction
                    ) AS calc
        CROSS APPLY (SELECT calc.GrossPay - calc.PFDeduction - @ProfessionalTax AS RawNetPay) AS net;

        UPDATE dbo.PayrollRun
        SET Status = 'Finalised', FinalisedAt = SYSUTCDATETIME()
        WHERE PayrollRunId = @PayrollRunId;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;
        THROW;
    END CATCH;

    SELECT PayrollRunId, [Month], [Year], Status, RunAt, FinalisedAt, EmployeeCount,
           TotalGrossPay, TotalPFDeduction, TotalProfessionalTax, TotalNetPay
    FROM dbo.vw_PayrollRunSummary
    WHERE PayrollRunId = @PayrollRunId;
END;
GO

-- GET /api/payroll/{month}/{year}?page=&pageSize=
-- Result set 1 = summary (empty if not run), result set 2 = one page of lines
CREATE OR ALTER PROCEDURE dbo.usp_GetPayrollRun
    @Month      INT,
    @Year       INT,
    @PageNumber INT = 1,
    @PageSize   INT = 20
AS
BEGIN
    SET NOCOUNT ON;

    IF @Month IS NULL OR @Month NOT BETWEEN 1 AND 12
        THROW 50001, 'Month must be between 1 and 12.', 1;
    IF @Year IS NULL OR @Year NOT BETWEEN 2000 AND 2100
        THROW 50001, 'Year must be between 2000 and 2100.', 1;
    IF @PageNumber IS NULL OR @PageNumber < 1
        THROW 50001, 'Page number must be 1 or greater.', 1;
    IF @PageSize IS NULL OR @PageSize NOT BETWEEN 1 AND 100
        THROW 50001, 'Page size must be between 1 and 100.', 1;

    DECLARE @PayrollRunId INT =
        (SELECT PayrollRunId FROM dbo.PayrollRun WHERE [Year] = @Year AND [Month] = @Month);

    SELECT PayrollRunId, [Month], [Year], Status, RunAt, FinalisedAt, EmployeeCount,
           TotalGrossPay, TotalPFDeduction, TotalProfessionalTax, TotalNetPay
    FROM dbo.vw_PayrollRunSummary
    WHERE PayrollRunId = @PayrollRunId;

    SELECT d.PayrollRunId, d.EmployeeId, d.EmployeeCode, d.EmployeeName AS Name, d.DepartmentName, d.Designation,
           d.BasicSalary, d.WorkingDays, d.DaysPresent,
           d.GrossPay, d.PFDeduction, d.ProfessionalTax, d.NetPay, d.Remarks
    FROM dbo.PayrollRunDetail d
    WHERE d.PayrollRunId = @PayrollRunId
    ORDER BY d.EmployeeName, d.EmployeeId
    OFFSET (@PageNumber - 1) * @PageSize ROWS
    FETCH NEXT @PageSize ROWS ONLY;
END;
GO

-- GET /api/payroll/{runId}/slip/{employeeId}
CREATE OR ALTER PROCEDURE dbo.usp_GetPayslip
    @PayrollRunId INT,
    @EmployeeId   INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        r.PayrollRunId, r.[Month], r.[Year], r.Status,
        TODATETIMEOFFSET(r.FinalisedAt, '+00:00') AS FinalisedAt,
        d.EmployeeId, d.EmployeeCode, d.EmployeeName AS Name, d.DepartmentName, d.Designation,
        d.BasicSalary, d.WorkingDays, d.DaysPresent,
        d.GrossPay, d.PFDeduction, d.ProfessionalTax, d.NetPay, d.Remarks
    FROM dbo.PayrollRunDetail d
    JOIN dbo.PayrollRun r ON r.PayrollRunId = d.PayrollRunId
    WHERE d.PayrollRunId = @PayrollRunId
      AND d.EmployeeId   = @EmployeeId;
END;
GO

PRINT 'Stored procedures ready.';
GO
