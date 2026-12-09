/*
    208_rule_out_of_pattern.sql
    Rule 8 of 9: OutOfPattern

    WHAT IT CHECKS
        An employee billing time to a client project they are not assigned to.

    WHY IT MATTERS TO AN INVOICE
        Most of the time this is a wrong project number: 25-019 typed as
        25-029. The hours are real, but they are on the wrong client's
        invoice, and the right client is not billed at all.

    READS
        vw_EntryDetails and ProjectAssignments. Only lines with Status
        'Submitted' or 'Approved'.

    WRITES
        One row in Flags per line:
            RuleCode       'OutOfPattern'
            EntryId        the line
            Severity       'Medium'
            Reason         the employee and the project they are not on
            DollarsAtRisk  the line's BillableAmount

    EDGE CASES
        - Client projects only (ChargeType = 'Regular'). Everyone charges to
          the Overhead projects (General Office, Time Off) and nobody is
          assigned to them, so without this condition every vacation day
          would be flagged.
        - Sometimes the hours are right and the assignment list is what is
          out of date (someone helped out for a day). That is a Dismiss, and
          the reason this is Medium and not High.

    HOW IT WORKS
        NOT EXISTS is the whole rule: keep the line when no assignment can be
        found for that employee on that project.

    HOW TO TRY IT
        EXEC dbo.usp_RunAllRules;
        SELECT * FROM dbo.Flags WHERE RuleCode = 'OutOfPattern';
        SELECT * FROM dbo.vw_Scorecard WHERE RuleCode = 'OutOfPattern';   -- 20 planted
*/
CREATE OR ALTER PROCEDURE dbo.usp_FlagOutOfPattern
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO dbo.Flags (RuleCode, EntryId, Severity, Reason, DollarsAtRisk)
    SELECT
        'OutOfPattern',
        e.EntryId,
        'Medium',
        CONCAT(e.EmployeeName, ' is not assigned to ', e.ProjectNumber, ' ', e.ProjectName, '.'),
        e.BillableAmount
    FROM dbo.vw_EntryDetails AS e
    WHERE e.Status IN ('Submitted', 'Approved')
      AND e.ChargeType = 'Regular'
      AND NOT EXISTS
          (SELECT 1
           FROM dbo.ProjectAssignments AS pa
           WHERE pa.ProjectId = e.ProjectId
             AND pa.EmployeeId = e.EmployeeId);
END;
GO
