/*
    004_tables_time.sql

    Where the hours live.

    CalendarEvents    meetings and site visits from each employee's calendar.
                      The Capture stage reads these to suggest timesheet lines.
    TimesheetEntries  one row per employee, per day, per project / phase /
                      task / labor code. This is the table every audit rule
                      reads and every invoice is built from.
*/

CREATE TABLE dbo.CalendarEvents
(
    CalendarEventId  INT IDENTITY(1,1) NOT NULL,
    EmployeeId       INT               NOT NULL,
    Subject          NVARCHAR(200)     NOT NULL,   -- e.g. '24-118 site meeting with contractor'
    StartsAt         DATETIME2(0)      NOT NULL,
    EndsAt           DATETIME2(0)      NOT NULL,

    -- The project this event belongs to, when one could be worked out
    -- (for example from a project number in the subject). NULL when the
    -- event could not be matched, such as 'Dentist'.
    ProjectId        INT               NULL,

    CONSTRAINT PK_CalendarEvents PRIMARY KEY (CalendarEventId),
    CONSTRAINT FK_CalendarEvents_Employee
        FOREIGN KEY (EmployeeId) REFERENCES dbo.Employees (EmployeeId),
    CONSTRAINT FK_CalendarEvents_Project
        FOREIGN KEY (ProjectId) REFERENCES dbo.Projects (ProjectId),
    CONSTRAINT CK_CalendarEvents_EndsAfterStart CHECK (EndsAt > StartsAt)
);

-- The Capture screen loads one employee's events for one week.
CREATE INDEX IX_CalendarEvents_Employee_StartsAt
    ON dbo.CalendarEvents (EmployeeId, StartsAt);

CREATE TABLE dbo.TimesheetEntries
(
    EntryId      INT IDENTITY(1,1) NOT NULL,
    EmployeeId   INT               NOT NULL,
    ProjectId    INT               NOT NULL,
    PhaseId      INT               NOT NULL,
    TaskId       INT               NOT NULL,
    LaborCodeId  INT               NOT NULL,
    WorkDate     DATE              NOT NULL,   -- the day the work was done
    Hours        DECIMAL(5,2)      NOT NULL,
    Comment      NVARCHAR(400)     NULL,       -- what was done; clients read this on the invoice backup

    -- When the row was typed in. Compared with WorkDate to find late entries.
    EnteredAt    DATETIME2(0)      NOT NULL CONSTRAINT DF_TimesheetEntries_EnteredAt DEFAULT (SYSDATETIME()),

    -- Manual    = typed by the employee.
    -- Suggested = pre-filled by TimeCheck from a calendar event or assignment.
    -- Imported  = loaded from a CSV file.
    Source       VARCHAR(10)       NOT NULL,

    -- For Suggested lines only: what the suggestion was based on.
    -- Calendar   = a calendar event that names the project.
    -- Assignment = the employee's project assignments and last week's timesheet.
    SuggestedFrom VARCHAR(10)      NULL,

    -- Draft > Submitted > Approved. Only Approved hours reach payroll and invoices.
    Status       VARCHAR(10)       NOT NULL CONSTRAINT DF_TimesheetEntries_Status DEFAULT ('Draft'),

    CONSTRAINT PK_TimesheetEntries PRIMARY KEY (EntryId),
    CONSTRAINT FK_TimesheetEntries_Employee
        FOREIGN KEY (EmployeeId) REFERENCES dbo.Employees (EmployeeId),
    CONSTRAINT FK_TimesheetEntries_LaborCode
        FOREIGN KEY (LaborCodeId) REFERENCES dbo.LaborCodes (LaborCodeId),

    -- Project, phase and task are all stored on the entry because that is how
    -- a timesheet line reads, and it keeps the audit rule queries short. These
    -- two foreign keys make sure the three always agree: the phase must belong
    -- to the project, and the task must belong to the phase. (The link to
    -- Projects itself is covered by the first one.)
    CONSTRAINT FK_TimesheetEntries_Phase_Project
        FOREIGN KEY (PhaseId, ProjectId) REFERENCES dbo.Phases (PhaseId, ProjectId),
    CONSTRAINT FK_TimesheetEntries_Task_Phase
        FOREIGN KEY (TaskId, PhaseId) REFERENCES dbo.Tasks (TaskId, PhaseId),

    CONSTRAINT CK_TimesheetEntries_Hours CHECK (Hours > 0 AND Hours <= 24),
    CONSTRAINT CK_TimesheetEntries_Source CHECK (Source IN ('Manual', 'Suggested', 'Imported')),
    CONSTRAINT CK_TimesheetEntries_SuggestedFrom CHECK (SuggestedFrom IN ('Calendar', 'Assignment')),
    CONSTRAINT CK_TimesheetEntries_Status CHECK (Status IN ('Draft', 'Submitted', 'Approved'))

    -- Deliberately no UNIQUE constraint on employee / task / date. Duplicate
    -- lines are one of the mistakes TimeCheck exists to find, so the table
    -- has to be able to hold them.
);

-- The Capture screen and the per-day rules look up one employee's days.
CREATE INDEX IX_TimesheetEntries_Employee_WorkDate
    ON dbo.TimesheetEntries (EmployeeId, WorkDate);

-- The budget rule and the draft invoice add up hours per phase.
CREATE INDEX IX_TimesheetEntries_Phase
    ON dbo.TimesheetEntries (PhaseId);
GO
