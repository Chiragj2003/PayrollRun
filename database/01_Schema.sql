-- 01_Schema.sql : PayrollDb tables, constraints, indexes and triggers
-- Safe to re-run: objects are only created if they don't exist (tables are never dropped).
SET NOCOUNT ON;
GO

IF DB_ID(N'PayrollDb') IS NULL
    CREATE DATABASE PayrollDb;
GO

USE PayrollDb;
GO

-- Department
IF OBJECT_ID(N'dbo.Department', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Department
    (
        DepartmentId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Department PRIMARY KEY,
        Name         NVARCHAR(100)     NOT NULL CONSTRAINT UQ_Department_Name UNIQUE
    );
END;
GO

-- Employee
IF OBJECT_ID(N'dbo.Employee', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Employee
    (
        EmployeeId    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Employee PRIMARY KEY,
        EmployeeCode  VARCHAR(20)       NOT NULL CONSTRAINT UQ_Employee_EmployeeCode UNIQUE,
        FullName      NVARCHAR(150)     NOT NULL,
        DepartmentId  INT               NOT NULL
            CONSTRAINT FK_Employee_Department REFERENCES dbo.Department (DepartmentId),
        Designation   NVARCHAR(100)     NOT NULL,
        BasicSalary   DECIMAL(12,2)     NOT NULL CONSTRAINT CK_Employee_BasicSalary CHECK (BasicSalary > 0),
        DateOfJoining DATE              NOT NULL,
        IsActive      BIT               NOT NULL CONSTRAINT DF_Employee_IsActive DEFAULT (1),
        CreatedAt     DATETIME2(0)      NOT NULL CONSTRAINT DF_Employee_CreatedAt DEFAULT (SYSUTCDATETIME())
    );

    -- SQL Server doesn't index foreign keys automatically
    CREATE INDEX IX_Employee_DepartmentId ON dbo.Employee (DepartmentId);
END;
GO

-- Attendance: one row per employee per month
IF OBJECT_ID(N'dbo.Attendance', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Attendance
    (
        AttendanceId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Attendance PRIMARY KEY,
        EmployeeId   INT               NOT NULL
            CONSTRAINT FK_Attendance_Employee REFERENCES dbo.Employee (EmployeeId),
        [Year]       SMALLINT          NOT NULL CONSTRAINT CK_Attendance_Year  CHECK ([Year]  BETWEEN 2000 AND 2100),
        [Month]      TINYINT           NOT NULL CONSTRAINT CK_Attendance_Month CHECK ([Month] BETWEEN 1 AND 12),
        WorkingDays  TINYINT           NOT NULL CONSTRAINT CK_Attendance_WorkingDays CHECK (WorkingDays BETWEEN 1 AND 31),
        DaysPresent  TINYINT           NOT NULL,

        CONSTRAINT CK_Attendance_DaysPresent CHECK (DaysPresent BETWEEN 0 AND WorkingDays),
        -- Year/Month first: payroll reads one whole month at a time
        CONSTRAINT UQ_Attendance_Period_Employee UNIQUE ([Year], [Month], EmployeeId)
    );

    CREATE INDEX IX_Attendance_EmployeeId ON dbo.Attendance (EmployeeId);
END;
GO

-- PayrollRun: one run per month
IF OBJECT_ID(N'dbo.PayrollRun', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PayrollRun
    (
        PayrollRunId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PayrollRun PRIMARY KEY,
        [Year]       SMALLINT          NOT NULL CONSTRAINT CK_PayrollRun_Year  CHECK ([Year]  BETWEEN 2000 AND 2100),
        [Month]      TINYINT           NOT NULL CONSTRAINT CK_PayrollRun_Month CHECK ([Month] BETWEEN 1 AND 12),
        Status       VARCHAR(10)       NOT NULL CONSTRAINT DF_PayrollRun_Status DEFAULT ('Draft')
            CONSTRAINT CK_PayrollRun_Status CHECK (Status IN ('Draft', 'Finalised')),
        RunAt        DATETIME2(0)      NOT NULL CONSTRAINT DF_PayrollRun_RunAt DEFAULT (SYSUTCDATETIME()),
        FinalisedAt  DATETIME2(0)      NULL,

        CONSTRAINT UQ_PayrollRun_Period UNIQUE ([Year], [Month]),
        CONSTRAINT CK_PayrollRun_FinalisedAt CHECK (
            (Status = 'Finalised' AND FinalisedAt IS NOT NULL) OR
            (Status = 'Draft'     AND FinalisedAt IS NULL))
    );
END;
GO

-- PayrollRunDetail: one line per employee per run.
-- Employee details are copied at run time so old payslips don't change later.
IF OBJECT_ID(N'dbo.PayrollRunDetail', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PayrollRunDetail
    (
        PayrollRunDetailId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PayrollRunDetail PRIMARY KEY,
        PayrollRunId       INT               NOT NULL
            CONSTRAINT FK_PayrollRunDetail_PayrollRun REFERENCES dbo.PayrollRun (PayrollRunId),
        EmployeeId         INT               NOT NULL
            CONSTRAINT FK_PayrollRunDetail_Employee REFERENCES dbo.Employee (EmployeeId),

        EmployeeCode       VARCHAR(20)       NOT NULL,
        EmployeeName       NVARCHAR(150)     NOT NULL,
        DepartmentName     NVARCHAR(100)     NOT NULL,
        Designation        NVARCHAR(100)     NOT NULL,
        BasicSalary        DECIMAL(12,2)     NOT NULL,
        WorkingDays        TINYINT           NOT NULL,
        DaysPresent        TINYINT           NOT NULL,

        GrossPay           DECIMAL(12,2)     NOT NULL,
        PFDeduction        DECIMAL(12,2)     NOT NULL,
        ProfessionalTax    DECIMAL(12,2)     NOT NULL,
        NetPay             DECIMAL(12,2)     NOT NULL,
        Remarks            NVARCHAR(250)     NULL,

        CONSTRAINT UQ_PayrollRunDetail_Run_Employee UNIQUE (PayrollRunId, EmployeeId),
        CONSTRAINT CK_PayrollRunDetail_Days CHECK (WorkingDays > 0 AND DaysPresent BETWEEN 0 AND WorkingDays),
        CONSTRAINT CK_PayrollRunDetail_Amounts CHECK (
            BasicSalary > 0 AND GrossPay >= 0 AND PFDeduction >= 0 AND ProfessionalTax >= 0 AND NetPay >= 0)
    );

    CREATE INDEX IX_PayrollRunDetail_EmployeeId ON dbo.PayrollRunDetail (EmployeeId);
END;
GO

-- Finalised runs are read-only (error 50004).
-- Draft -> Finalised is allowed because the old row was still Draft.
CREATE OR ALTER TRIGGER dbo.TR_PayrollRun_BlockChangesWhenFinalised
ON dbo.PayrollRun
AFTER UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (SELECT 1 FROM deleted WHERE Status = 'Finalised')
        THROW 50004, 'This payroll run is finalised and cannot be edited or deleted.', 1;
END;
GO

CREATE OR ALTER TRIGGER dbo.TR_PayrollRunDetail_BlockChangesWhenFinalised
ON dbo.PayrollRunDetail
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (
        SELECT 1
        FROM dbo.PayrollRun r
        WHERE r.Status = 'Finalised'
          AND (   r.PayrollRunId IN (SELECT PayrollRunId FROM inserted)
               OR r.PayrollRunId IN (SELECT PayrollRunId FROM deleted)))
        THROW 50004, 'This payroll run is finalised; its payslip lines cannot be added, edited or deleted.', 1;
END;
GO

PRINT 'Schema ready.';
GO
