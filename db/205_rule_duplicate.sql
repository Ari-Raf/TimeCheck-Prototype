/*
    205_rule_duplicate.sql
    Rule 5 of 9: Duplicate                                (worked example)

    WHAT IT CHECKS
        The same employee, project, phase, task, date and hours appearing
        more than once. The first line is left alone; every extra copy is
        flagged.

    WHY IT MATTERS TO AN INVOICE
        A duplicate line bills the client twice for the same work. It is the
        easiest mistake for a client to spot and the hardest to explain.

    READS
        vw_EntryDetails.

    WRITES
        One row in Flags per extra copy:
            RuleCode       'Duplicate'
            EntryId        the extra copy (not the original)
            Severity       'High'
            Reason         what it duplicates
            DollarsAtRisk  the billable value of the extra copy

    HOW IT WORKS
        ROW_NUMBER() numbers the lines inside each group of identical lines:
        1, 2, 3 ... in the order they were entered. A group with no duplicate
        only has a number 1. Anything numbered 2 or higher is a copy.

    HOW TO TRY IT
        EXEC dbo.usp_RunAllRules;
        SELECT * FROM dbo.Flags WHERE RuleCode = 'Duplicate';
*/
CREATE OR ALTER PROCEDURE dbo.usp_FlagDuplicate
AS
BEGIN
    SET NOCOUNT ON;

    WITH NumberedCopies AS
    (
        SELECT
            e.EntryId,
            e.EmployeeName,
            e.WorkDate,
            e.Hours,
            e.BillableAmount,
            ROW_NUMBER() OVER (PARTITION BY e.EmployeeId, e.ProjectId, e.PhaseId, e.TaskId, e.WorkDate, e.Hours
                               ORDER BY e.EntryId) AS CopyNumber
        FROM dbo.vw_EntryDetails AS e
        WHERE e.Status IN ('Submitted', 'Approved')
    )
    INSERT INTO dbo.Flags (RuleCode, EntryId, Severity, Reason, DollarsAtRisk)
    SELECT
        'Duplicate',
        nc.EntryId,
        'High',
        CONCAT(nc.EmployeeName, ' already has a ', FORMAT(nc.Hours, '0.##'), '-hour line on this project, phase and task on ',
               FORMAT(nc.WorkDate, 'MMM d, yyyy'), '. This looks like the same line entered twice.'),
        nc.BillableAmount
    FROM NumberedCopies AS nc
    WHERE nc.CopyNumber > 1;
END;
GO
