/*
    201_rule_closed_phase.sql
    Rule 1 of 9: ClosedPhase                              (worked example)

    WHAT IT CHECKS
        Hours dated after the closing date of the phase they are charged to,
        or after the closing date of the whole project.

    WHY IT MATTERS TO AN INVOICE
        A closed phase has usually been billed in full. Hours that land on it
        afterwards either go out on an invoice the client is not expecting,
        or sit unbilled where nobody is looking. Either way someone has to
        notice, and that is usually the client.

    READS
        vw_EntryDetails (the timesheet line), Phases and Projects (status and
        closing date).

    WRITES
        One row in Flags per offending line:
            RuleCode       'ClosedPhase'
            EntryId        the line
            Severity       'High'
            Reason         which phase or project closed, and when
            DollarsAtRisk  the billable value of the line

    HOW TO TRY IT
        EXEC dbo.usp_RunAllRules;
        SELECT * FROM dbo.Flags WHERE RuleCode = 'ClosedPhase';
*/
CREATE OR ALTER PROCEDURE dbo.usp_FlagClosedPhase
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO dbo.Flags (RuleCode, EntryId, Severity, Reason, DollarsAtRisk)
    SELECT
        'ClosedPhase',
        e.EntryId,
        'High',
        -- Say which of the two closed. If both did, the project is the bigger news.
        CASE WHEN pr.Status = 'Closed' AND e.WorkDate > pr.ClosedDate
             THEN CONCAT('Project ', e.ProjectNumber, ' closed on ', FORMAT(pr.ClosedDate, 'MMM d, yyyy'),
                         '. These hours are dated ', FORMAT(e.WorkDate, 'MMM d, yyyy'), '.')
             ELSE CONCAT('Phase ', e.PhaseCode, ' ', e.PhaseName, ' closed on ', FORMAT(ph.ClosedDate, 'MMM d, yyyy'),
                         '. These hours are dated ', FORMAT(e.WorkDate, 'MMM d, yyyy'), '.')
        END,
        e.BillableAmount
    FROM dbo.vw_EntryDetails AS e
    JOIN dbo.Phases   AS ph ON ph.PhaseId   = e.PhaseId
    JOIN dbo.Projects AS pr ON pr.ProjectId = e.ProjectId
    -- Draft lines are still on the employee's desk, so they are not audited yet.
    WHERE e.Status IN ('Submitted', 'Approved')
      -- Hours dated on or before the closing date are fine: the phase was
      -- still open when the work was done.
      AND (   (ph.Status = 'Closed' AND e.WorkDate > ph.ClosedDate)
           OR (pr.Status = 'Closed' AND e.WorkDate > pr.ClosedDate));
END;
GO
