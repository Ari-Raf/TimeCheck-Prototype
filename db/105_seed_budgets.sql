/*
    105_seed_budgets.sql

    Gives every client phase a budget, then makes five phases over budget and
    records the over-budget lines in SeededErrors.

    This runs after the timesheets exist so each budget can be sized against
    the hours actually charged. Overhead phases keep an empty budget.
*/

-- Hours charged to each phase so far.
SELECT e.PhaseId, SUM(e.Hours) AS HoursCharged
INTO #PhaseHours
FROM dbo.TimesheetEntries AS e
GROUP BY e.PhaseId;

--------------------------------------------------------------------------
-- 1. A comfortable budget for every client phase
--------------------------------------------------------------------------
-- A phase with hours gets a budget 1.3 to 2.4 times what has been charged,
-- rounded up to the next 10 hours, so it reads as 40% to 75% spent.
-- A phase nobody has charged to yet gets 40 to 230 hours.
UPDATE ph
SET ph.BudgetedHours =
        CASE WHEN h.HoursCharged IS NULL
             THEN 40 + 10 * dbo.fn_SampleNumber(CONCAT('budget|', pr.ProjectNumber, '|', ph.PhaseCode), 20)
             ELSE CEILING(h.HoursCharged
                          * (1.3 + dbo.fn_SampleNumber(CONCAT('budget|', pr.ProjectNumber, '|', ph.PhaseCode), 12) / 10.0)
                          / 10) * 10
        END
FROM dbo.Phases AS ph
JOIN dbo.Projects AS pr ON pr.ProjectId = ph.ProjectId
LEFT JOIN #PhaseHours AS h ON h.PhaseId = ph.PhaseId
WHERE pr.ChargeType = 'Regular';

--------------------------------------------------------------------------
-- 2. Five phases that have run past their budget
--------------------------------------------------------------------------
-- Candidates are open phases with at least 60 hours whose total sits 4 to
-- 9.5 hours above a round ten (for example 187.5). Dropping the budget to
-- that round ten (180) leaves the last few lines over budget, and the
-- budget still looks like a number a project manager would have set.
SELECT TOP (5) ph.PhaseId, FLOOR(h.HoursCharged / 10) * 10 AS NewBudget
INTO #OverBudgetPhases
FROM dbo.Phases AS ph
JOIN dbo.Projects AS pr ON pr.ProjectId = ph.ProjectId
JOIN #PhaseHours AS h ON h.PhaseId = ph.PhaseId
WHERE pr.ChargeType = 'Regular'
  AND pr.Status = 'Open'
  AND ph.Status = 'Open'
  AND h.HoursCharged >= 60
  AND h.HoursCharged % 10 BETWEEN 4 AND 9.5
ORDER BY dbo.fn_SampleNumber(CONCAT('over|', pr.ProjectNumber, '|', ph.PhaseCode), 1000000), ph.PhaseId;

UPDATE ph
SET ph.BudgetedHours = ob.NewBudget
FROM dbo.Phases AS ph
JOIN #OverBudgetPhases AS ob ON ob.PhaseId = ph.PhaseId;

--------------------------------------------------------------------------
-- 3. Budgeted fee: budgeted hours at a blended rate of $118 to $152
--------------------------------------------------------------------------
UPDATE ph
SET ph.BudgetedFee =
        ROUND(ph.BudgetedHours
              * (118 + dbo.fn_SampleNumber(CONCAT('fee|', pr.ProjectNumber, '|', ph.PhaseCode), 35)),
              -2)   -- to the nearest $100
FROM dbo.Phases AS ph
JOIN dbo.Projects AS pr ON pr.ProjectId = ph.ProjectId
WHERE pr.ChargeType = 'Regular';

--------------------------------------------------------------------------
-- 4. Record the over-budget lines in the answer key
--------------------------------------------------------------------------
-- A line is over budget when the hours charged to its phase up to and
-- including that line (in date order) come to more than the budget.
--
-- This is worked out with a plain subquery on purpose. The OverBudget rule
-- uses a running total (SUM ... OVER) instead. Getting the same answer two
-- different ways is what makes the scorecard a real check.
INSERT INTO dbo.SeededErrors (RuleCode, EntryId, PhaseId, Note)
SELECT 'OverBudget', e.EntryId, e.PhaseId, 'Phase budget set below the hours already charged to it'
FROM dbo.TimesheetEntries AS e
JOIN #OverBudgetPhases AS ob ON ob.PhaseId = e.PhaseId
WHERE (SELECT SUM(earlier.Hours)
       FROM dbo.TimesheetEntries AS earlier
       WHERE earlier.PhaseId = e.PhaseId
         AND (earlier.WorkDate < e.WorkDate
              OR (earlier.WorkDate = e.WorkDate AND earlier.EntryId <= e.EntryId))
      ) > ob.NewBudget
ORDER BY e.EntryId;

DROP TABLE #PhaseHours;
DROP TABLE #OverBudgetPhases;
GO
