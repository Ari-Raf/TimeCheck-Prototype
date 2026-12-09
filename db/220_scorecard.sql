/*
    220_scorecard.sql

    vw_Scorecard marks the audit rules against the answer key.

    For each rule it reports:
        Seeded          how many mistakes were planted for this rule
        Caught          how many of those the rule flagged
        Missed          how many it did not (Seeded - Caught)
        FalsePositives  things the rule flagged that were not planted

    A flag "catches" a planted mistake when the rule code is the same and
    they point at the same thing: the same timesheet line, or, for mistakes
    that have no line (a missing day), the same employee and day.

    A flag counts whatever its status. Fixing or dismissing a flag does not
    un-catch the mistake.

    Only the period the mistakes were planted in is marked. Time confirmed
    in the sample week afterwards can raise real flags of its own, and those
    are not false positives: nothing was planted there to compare against.

    Example:
        SELECT * FROM dbo.vw_Scorecard ORDER BY RuleCode;
*/
CREATE OR ALTER VIEW dbo.vw_Scorecard
AS
WITH Seeded AS
(
    -- The answer key, with the work date looked up for line-level mistakes.
    SELECT s.SeededErrorId, s.RuleCode, s.EntryId, s.EmployeeId,
           s.WorkDate                    AS DayWorkDate,   -- only filled in for whole-day mistakes
           ISNULL(e.WorkDate, s.WorkDate) AS WorkDate
    FROM dbo.SeededErrors AS s
    LEFT JOIN dbo.TimesheetEntries AS e ON e.EntryId = s.EntryId
),
MarkedPeriod AS
(
    SELECT MIN(WorkDate) AS FirstDate, MAX(WorkDate) AS LastDate
    FROM Seeded
),
FlaggedThings AS
(
    -- What each rule flagged inside the marked period. DISTINCT, because a
    -- problem that was fixed and then came back has two flags but is still
    -- one problem.
    SELECT DISTINCT f.RuleCode, f.EntryId, f.EmployeeId, f.WorkDate AS DayWorkDate
    FROM dbo.Flags AS f
    LEFT JOIN dbo.TimesheetEntries AS e ON e.EntryId = f.EntryId
    CROSS JOIN MarkedPeriod AS mp
    WHERE ISNULL(e.WorkDate, f.WorkDate) BETWEEN mp.FirstDate AND mp.LastDate
),
SeededMarked AS
(
    -- Each planted mistake, with a 1 if some flag caught it and a 0 if not.
    SELECT s.RuleCode,
           CASE WHEN EXISTS
                    (SELECT 1
                     FROM FlaggedThings AS ft
                     WHERE ft.RuleCode = s.RuleCode
                       AND (   ft.EntryId = s.EntryId
                            OR (s.EntryId IS NULL AND ft.EntryId IS NULL
                                AND ft.EmployeeId = s.EmployeeId
                                AND ft.DayWorkDate = s.DayWorkDate)))
                THEN 1 ELSE 0 END AS IsCaught
    FROM Seeded AS s
),
SeededPerRule AS
(
    SELECT sm.RuleCode, COUNT(*) AS Seeded, SUM(sm.IsCaught) AS Caught
    FROM SeededMarked AS sm
    GROUP BY sm.RuleCode
),
FalsePositivesPerRule AS
(
    SELECT ft.RuleCode, COUNT(*) AS FalsePositives
    FROM FlaggedThings AS ft
    WHERE NOT EXISTS
          (SELECT 1
           FROM Seeded AS s
           WHERE s.RuleCode = ft.RuleCode
             AND (   s.EntryId = ft.EntryId
                  OR (s.EntryId IS NULL AND ft.EntryId IS NULL
                      AND s.EmployeeId = ft.EmployeeId
                      AND s.DayWorkDate = ft.DayWorkDate)))
    GROUP BY ft.RuleCode
)
-- FULL JOIN so a rule shows up even if it only has planted mistakes (not
-- written yet) or only has false positives (a new rule with no answer key).
SELECT
    ISNULL(sp.RuleCode, fp.RuleCode)          AS RuleCode,
    ISNULL(sp.Seeded, 0)                      AS Seeded,
    ISNULL(sp.Caught, 0)                      AS Caught,
    ISNULL(sp.Seeded, 0) - ISNULL(sp.Caught, 0) AS Missed,
    ISNULL(fp.FalsePositives, 0)              AS FalsePositives
FROM SeededPerRule AS sp
FULL JOIN FalsePositivesPerRule AS fp ON fp.RuleCode = sp.RuleCode;
GO
