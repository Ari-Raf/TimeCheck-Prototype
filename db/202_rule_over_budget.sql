/*
    202_rule_over_budget.sql
    Rule 2 of 9: OverBudget                               (worked example)

    WHAT IT CHECKS
        Lines that take a phase past its budgeted hours. Every line from the
        one that crosses the budget onwards is flagged.

    WHY IT MATTERS TO AN INVOICE
        On a fixed-fee phase, hours past the budget cannot be billed, so they
        are a write-off. On a time-and-materials phase they can be billed,
        but the client was told a number and is about to be surprised. The
        project manager needs to decide before the invoice goes out, not
        after.

    READS
        vw_EntryDetails (the timesheet lines) and Phases (the budget).

    WRITES
        One row in Flags per line past the budget:
            RuleCode       'OverBudget'
            EntryId        the line
            PhaseId        the phase that is over
            Severity       'Medium'
            Reason         the budget, and the phase total after this line
            DollarsAtRisk  the billable value of the hours past the budget.
                           For the line that crosses the budget, only the part
                           above the budget counts.

    HOW IT WORKS
        A running total. For each phase, lines are put in date order and
        SUM(...) OVER adds them up one at a time, so every line knows the
        phase total "as of this line". A line is over budget when that total
        is more than the phase's budget.

    HOW TO TRY IT
        EXEC dbo.usp_RunAllRules;
        SELECT * FROM dbo.Flags WHERE RuleCode = 'OverBudget';
*/
CREATE OR ALTER PROCEDURE dbo.usp_FlagOverBudget
AS
BEGIN
    SET NOCOUNT ON;

    WITH RunningTotals AS
    (
        SELECT
            e.EntryId,
            e.PhaseId,
            e.PhaseCode,
            e.PhaseName,
            e.Hours,
            e.HourlyRate,
            e.ChargeType,
            -- EntryId breaks ties between lines on the same date, so the
            -- order (and so the answer) is the same on every run.
            SUM(e.Hours) OVER (PARTITION BY e.PhaseId
                               ORDER BY e.WorkDate, e.EntryId
                               ROWS UNBOUNDED PRECEDING) AS PhaseHoursToDate
        FROM dbo.vw_EntryDetails AS e
        WHERE e.Status IN ('Submitted', 'Approved')
    )
    INSERT INTO dbo.Flags (RuleCode, EntryId, PhaseId, Severity, Reason, DollarsAtRisk)
    SELECT
        'OverBudget',
        rt.EntryId,
        rt.PhaseId,
        'Medium',
        CONCAT('Phase ', rt.PhaseCode, ' ', rt.PhaseName, ' has a budget of ', FORMAT(ph.BudgetedHours, '0.##'),
               ' hours. This line takes it to ', FORMAT(rt.PhaseHoursToDate, '0.##'), ' hours.'),
        -- Hours past the budget on this line, times the line's billing rate.
        -- If the phase was already over before this line, that is all of its
        -- hours. Otherwise it is only the part above the budget.
        CASE WHEN rt.PhaseHoursToDate - rt.Hours >= ph.BudgetedHours
             THEN rt.Hours
             ELSE rt.PhaseHoursToDate - ph.BudgetedHours
        END * rt.HourlyRate
    FROM RunningTotals AS rt
    JOIN dbo.Phases AS ph ON ph.PhaseId = rt.PhaseId
    -- A phase with no budget (BudgetedHours is NULL) can never be over it:
    -- comparing anything with NULL is never true, so those phases drop out here.
    WHERE rt.PhaseHoursToDate > ph.BudgetedHours
      AND rt.ChargeType = 'Regular';
END;
GO
