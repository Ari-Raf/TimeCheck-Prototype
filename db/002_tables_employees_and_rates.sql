/*
    002_tables_employees_and_rates.sql

    Who does the work, and what an hour of their work is billed at.

    LaborCodes    the kind of work being billed (Principal, Project Engineer,
                  Technologist, and so on). The labor code on a timesheet line
                  decides the billing rate, so a wrong labor code is a wrong
                  invoice.
    Employees     the people who fill in timesheets.
    BillingRates  the hourly rate for each labor code, with the date it took
                  effect, because firms normally raise rates once a year.
*/

CREATE TABLE dbo.LaborCodes
(
    LaborCodeId  INT IDENTITY(1,1) NOT NULL,
    Code         VARCHAR(10)       NOT NULL,   -- short code shown on timesheets, e.g. 'ENG2'
    Description  NVARCHAR(80)      NOT NULL,   -- e.g. 'Project Engineer'

    CONSTRAINT PK_LaborCodes PRIMARY KEY (LaborCodeId),
    CONSTRAINT UQ_LaborCodes_Code UNIQUE (Code)
);

CREATE TABLE dbo.Employees
(
    EmployeeId          INT IDENTITY(1,1) NOT NULL,
    EmployeeNumber      VARCHAR(10)       NOT NULL,   -- the number staff know, e.g. '1042'
    FirstName           NVARCHAR(50)      NOT NULL,
    LastName            NVARCHAR(50)      NOT NULL,
    Title               NVARCHAR(80)      NOT NULL,   -- job title, e.g. 'Civil Technologist'

    -- The labor code this person normally charges under. Used for overhead
    -- time (vacation, sick, general office) where there is no project
    -- assignment to say which labor code applies.
    DefaultLaborCodeId  INT               NOT NULL,

    CONSTRAINT PK_Employees PRIMARY KEY (EmployeeId),
    CONSTRAINT UQ_Employees_EmployeeNumber UNIQUE (EmployeeNumber),
    CONSTRAINT FK_Employees_DefaultLaborCode
        FOREIGN KEY (DefaultLaborCodeId) REFERENCES dbo.LaborCodes (LaborCodeId)
);

CREATE TABLE dbo.BillingRates
(
    BillingRateId  INT IDENTITY(1,1) NOT NULL,
    LaborCodeId    INT               NOT NULL,
    HourlyRate     DECIMAL(9,2)      NOT NULL,   -- dollars per hour billed to the client
    EffectiveFrom  DATE              NOT NULL,   -- first work date this rate applies to

    CONSTRAINT PK_BillingRates PRIMARY KEY (BillingRateId),
    CONSTRAINT FK_BillingRates_LaborCode
        FOREIGN KEY (LaborCodeId) REFERENCES dbo.LaborCodes (LaborCodeId),

    -- One rate per labor code per start date, so there is never a question
    -- about which rate applies on a given day.
    CONSTRAINT UQ_BillingRates_LaborCode_EffectiveFrom UNIQUE (LaborCodeId, EffectiveFrom),
    CONSTRAINT CK_BillingRates_HourlyRate CHECK (HourlyRate >= 0)
);
GO
