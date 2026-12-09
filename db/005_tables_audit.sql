/*
    005_tables_audit.sql

    What the Check stage produces, and the answer key it is marked against.

    Flags         one row each time an audit rule finds something that looks
                  wrong. This is what a project manager reviews.
    SeededErrors  the mistakes that were planted in the sample data on purpose,
                  and which rule is supposed to catch each one. Comparing Flags
                  with SeededErrors gives the scorecard: caught, missed, and
                  false positives per rule.

    Both tables point at "the thing that is wrong" in the same three ways:
      EntryId                 one timesheet line (most rules)
      PhaseId                 a phase (budget problems)
      EmployeeId + WorkDate   a whole day for one person (a day with no time
                              has no timesheet line to point at)
    At least one of the three must be filled in.

    If a timesheet line is deleted, its flags and its answer-key row are
    deleted with it (ON DELETE CASCADE). The mistake no longer exists, so
    there is nothing left to flag or to score.
*/

CREATE TABLE dbo.Flags
(
    FlagId         INT IDENTITY(1,1) NOT NULL,

    -- Which audit rule raised the flag, e.g. 'ClosedPhase'. Left as free text
    -- (no list of allowed values) so a new rule can be added by writing one
    -- stored procedure, without changing this table.
    RuleCode       VARCHAR(30)       NOT NULL,

    EntryId        INT               NULL,
    PhaseId        INT               NULL,
    EmployeeId     INT               NULL,
    WorkDate       DATE              NULL,

    Severity       VARCHAR(10)       NOT NULL,   -- High or Medium
    Reason         NVARCHAR(400)     NOT NULL,   -- plain-English sentence shown to the project manager
    DollarsAtRisk  DECIMAL(12,2)     NOT NULL CONSTRAINT DF_Flags_DollarsAtRisk DEFAULT (0),

    -- Open      = waiting for a project manager to look at it.
    -- Fixed     = the timesheet was corrected.
    -- Dismissed = reviewed and judged to be fine.
    Status         VARCHAR(10)       NOT NULL CONSTRAINT DF_Flags_Status DEFAULT ('Open'),
    CreatedAt      DATETIME2(0)      NOT NULL CONSTRAINT DF_Flags_CreatedAt DEFAULT (SYSDATETIME()),

    CONSTRAINT PK_Flags PRIMARY KEY (FlagId),
    CONSTRAINT FK_Flags_Entry
        FOREIGN KEY (EntryId) REFERENCES dbo.TimesheetEntries (EntryId) ON DELETE CASCADE,
    CONSTRAINT FK_Flags_Phase
        FOREIGN KEY (PhaseId) REFERENCES dbo.Phases (PhaseId),
    CONSTRAINT FK_Flags_Employee
        FOREIGN KEY (EmployeeId) REFERENCES dbo.Employees (EmployeeId),
    CONSTRAINT CK_Flags_Severity CHECK (Severity IN ('High', 'Medium')),
    CONSTRAINT CK_Flags_Status CHECK (Status IN ('Open', 'Fixed', 'Dismissed')),
    CONSTRAINT CK_Flags_PointsAtSomething CHECK
        (EntryId IS NOT NULL
         OR PhaseId IS NOT NULL
         OR (EmployeeId IS NOT NULL AND WorkDate IS NOT NULL))
);

-- The Check screen filters by status, and the chart counts flags per rule.
CREATE INDEX IX_Flags_Status_RuleCode
    ON dbo.Flags (Status, RuleCode);

CREATE TABLE dbo.SeededErrors
(
    SeededErrorId  INT IDENTITY(1,1) NOT NULL,
    RuleCode       VARCHAR(30)       NOT NULL,   -- the rule that should catch this mistake

    EntryId        INT               NULL,
    PhaseId        INT               NULL,
    EmployeeId     INT               NULL,
    WorkDate       DATE              NULL,

    Note           NVARCHAR(200)     NOT NULL,   -- what was done to make the data wrong

    CONSTRAINT PK_SeededErrors PRIMARY KEY (SeededErrorId),
    CONSTRAINT FK_SeededErrors_Entry
        FOREIGN KEY (EntryId) REFERENCES dbo.TimesheetEntries (EntryId) ON DELETE CASCADE,
    CONSTRAINT FK_SeededErrors_Phase
        FOREIGN KEY (PhaseId) REFERENCES dbo.Phases (PhaseId),
    CONSTRAINT FK_SeededErrors_Employee
        FOREIGN KEY (EmployeeId) REFERENCES dbo.Employees (EmployeeId),
    CONSTRAINT CK_SeededErrors_PointsAtSomething CHECK
        (EntryId IS NOT NULL
         OR PhaseId IS NOT NULL
         OR (EmployeeId IS NOT NULL AND WorkDate IS NOT NULL))
);
GO
