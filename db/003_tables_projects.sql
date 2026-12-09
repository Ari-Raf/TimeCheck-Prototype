/*
    003_tables_projects.sql

    The work breakdown structure: Project > Phase > Task, plus who is assigned
    to each project.

    Projects            one row per job, e.g. 24-118 Maple Ridge Subdivision.
    Phases              the stages of a project. Budgets live here, and a phase
                        can be closed while the project stays open.
    Tasks               the pieces of work inside a phase.
    ProjectAssignments  which employees work on which project, and the labor
                        code each one should charge under on that project.
*/

CREATE TABLE dbo.Projects
(
    ProjectId         INT IDENTITY(1,1) NOT NULL,
    ProjectNumber     VARCHAR(10)       NOT NULL,   -- e.g. '24-118'
    ProjectName       NVARCHAR(120)     NOT NULL,
    ClientName        NVARCHAR(120)     NOT NULL,   -- who the draft invoice is addressed to
    ProjectManagerId  INT               NOT NULL,

    -- Regular  = client work that is billed.
    -- Overhead = internal time (vacation, sick, general office). Never billed.
    --            Absences are recorded as hours on an Overhead project, so a
    --            day off still shows up on the timesheet.
    ChargeType        VARCHAR(10)       NOT NULL,

    Status            VARCHAR(10)       NOT NULL CONSTRAINT DF_Projects_Status DEFAULT ('Open'),
    ClosedDate        DATE              NULL,       -- last day hours may be charged

    CONSTRAINT PK_Projects PRIMARY KEY (ProjectId),
    CONSTRAINT UQ_Projects_ProjectNumber UNIQUE (ProjectNumber),
    CONSTRAINT FK_Projects_ProjectManager
        FOREIGN KEY (ProjectManagerId) REFERENCES dbo.Employees (EmployeeId),
    CONSTRAINT CK_Projects_ChargeType CHECK (ChargeType IN ('Regular', 'Overhead')),
    CONSTRAINT CK_Projects_Status CHECK (Status IN ('Open', 'Closed')),

    -- A closed project must say when it closed, and an open one must not.
    CONSTRAINT CK_Projects_ClosedDate CHECK
        ((Status = 'Closed' AND ClosedDate IS NOT NULL) OR
         (Status = 'Open'   AND ClosedDate IS NULL))
);

CREATE TABLE dbo.Phases
(
    PhaseId        INT IDENTITY(1,1) NOT NULL,
    ProjectId      INT               NOT NULL,
    PhaseCode      VARCHAR(10)       NOT NULL,   -- e.g. '01'
    PhaseName      NVARCHAR(120)     NOT NULL,   -- e.g. 'Detailed Design'

    -- NULL means the phase has no budget. Overhead phases have none.
    BudgetedHours  DECIMAL(9,2)      NULL,
    BudgetedFee    DECIMAL(12,2)     NULL,

    Status         VARCHAR(10)       NOT NULL CONSTRAINT DF_Phases_Status DEFAULT ('Open'),
    ClosedDate     DATE              NULL,       -- last day hours may be charged

    CONSTRAINT PK_Phases PRIMARY KEY (PhaseId),
    CONSTRAINT FK_Phases_Project
        FOREIGN KEY (ProjectId) REFERENCES dbo.Projects (ProjectId),
    CONSTRAINT UQ_Phases_Project_PhaseCode UNIQUE (ProjectId, PhaseCode),
    CONSTRAINT CK_Phases_Status CHECK (Status IN ('Open', 'Closed')),
    CONSTRAINT CK_Phases_ClosedDate CHECK
        ((Status = 'Closed' AND ClosedDate IS NOT NULL) OR
         (Status = 'Open'   AND ClosedDate IS NULL)),

    -- Looks redundant because PhaseId is already unique. It exists so that
    -- TimesheetEntries can point at (PhaseId, ProjectId) together, which stops
    -- an entry from naming a phase that belongs to a different project.
    CONSTRAINT UQ_Phases_Phase_Project UNIQUE (PhaseId, ProjectId)
);

CREATE TABLE dbo.Tasks
(
    TaskId    INT IDENTITY(1,1) NOT NULL,
    PhaseId   INT               NOT NULL,
    TaskCode  VARCHAR(10)       NOT NULL,   -- e.g. '010'
    TaskName  NVARCHAR(120)     NOT NULL,   -- e.g. 'Grading Plan'

    CONSTRAINT PK_Tasks PRIMARY KEY (TaskId),
    CONSTRAINT FK_Tasks_Phase
        FOREIGN KEY (PhaseId) REFERENCES dbo.Phases (PhaseId),
    CONSTRAINT UQ_Tasks_Phase_TaskCode UNIQUE (PhaseId, TaskCode),

    -- Same idea as UQ_Phases_Phase_Project: lets TimesheetEntries prove that
    -- its task really belongs to its phase.
    CONSTRAINT UQ_Tasks_Task_Phase UNIQUE (TaskId, PhaseId)
);

CREATE TABLE dbo.ProjectAssignments
(
    AssignmentId  INT IDENTITY(1,1) NOT NULL,
    ProjectId     INT               NOT NULL,
    EmployeeId    INT               NOT NULL,

    -- The labor code this employee is expected to charge under on this
    -- project. Charging under a different one changes the billing rate.
    LaborCodeId   INT               NOT NULL,

    CONSTRAINT PK_ProjectAssignments PRIMARY KEY (AssignmentId),
    CONSTRAINT FK_ProjectAssignments_Project
        FOREIGN KEY (ProjectId) REFERENCES dbo.Projects (ProjectId),
    CONSTRAINT FK_ProjectAssignments_Employee
        FOREIGN KEY (EmployeeId) REFERENCES dbo.Employees (EmployeeId),
    CONSTRAINT FK_ProjectAssignments_LaborCode
        FOREIGN KEY (LaborCodeId) REFERENCES dbo.LaborCodes (LaborCodeId),

    -- An employee is assigned to a project once, under one labor code.
    CONSTRAINT UQ_ProjectAssignments_Project_Employee UNIQUE (ProjectId, EmployeeId)
);
GO
