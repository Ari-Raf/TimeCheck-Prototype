/*
    104_seed_errors.sql

    Plants about 180 deliberate mistakes in the clean timesheets and writes
    each one down in SeededErrors. (The over-budget mistakes, about 20 more,
    are planted by 105_seed_budgets.sql.) SeededErrors is the answer key: the
    scorecard compares what the audit rules flag against this list.

    Mistakes planted here, by the rule that should catch them:

        MissingTime     25 days   a working day with every line deleted
        ImpossibleDay   15 days   10 hours added to one line (a typing slip)
        LateEntry       25 lines  entered 8 to 21 days after the work date
        RateMismatch    20 lines  labor code changed to the wrong one
        OutOfPattern    20 lines  moved to a project the employee is not on
        BlankComment    20 lines  comment removed
        Duplicate       30 lines  an exact copy of an existing line
        ClosedPhase     25 lines  hours added to a phase after it closed

    Two things keep the answer key trustworthy:
      - Which lines get picked is decided by fn_SampleNumber, so it is the
        same on every load.
      - A line is only ever used for one mistake (each step skips lines that
        are already in SeededErrors), so one rule's test never muddies
        another's.
*/

DECLARE @SampleWeekStart DATE = dbo.fn_SampleWeekStart();
DECLARE @HistoryStart    DATE = DATEADD(WEEK, -8, @SampleWeekStart);

--------------------------------------------------------------------------
-- MissingTime: delete a whole working day for 25 employee-days
--------------------------------------------------------------------------
-- Only days with client work are candidates, so a day off or a holiday is
-- never picked.
SELECT TOP (25) wd.EmployeeId, wd.WorkDate
INTO #MissingDays
FROM (SELECT DISTINCT e.EmployeeId, e.EmployeeNumber, e.WorkDate
      FROM dbo.vw_EntryDetails AS e
      WHERE e.ChargeType = 'Regular') AS wd
ORDER BY dbo.fn_SampleNumber(CONCAT('missing|', wd.EmployeeNumber, '|', DATEDIFF(DAY, @HistoryStart, wd.WorkDate)), 1000000),
         wd.EmployeeId, wd.WorkDate;

DELETE e
FROM dbo.TimesheetEntries AS e
JOIN #MissingDays AS md ON md.EmployeeId = e.EmployeeId AND md.WorkDate = e.WorkDate;

INSERT INTO dbo.SeededErrors (RuleCode, EmployeeId, WorkDate, Note)
SELECT 'MissingTime', md.EmployeeId, md.WorkDate, 'Every timesheet line for this working day was deleted'
FROM #MissingDays AS md
ORDER BY md.WorkDate, md.EmployeeId;

--------------------------------------------------------------------------
-- ImpossibleDay: add 10 hours to the biggest line on 15 employee-days
--------------------------------------------------------------------------
-- 4.5 becomes 14.5, as if a "1" was typed in front. A normal day is at least
-- 7.5 hours, so the day total always ends up above 16.
SELECT TOP (15) wd.EmployeeId, wd.WorkDate
INTO #ImpossibleDays
FROM (SELECT DISTINCT e.EmployeeId, e.EmployeeNumber, e.WorkDate
      FROM dbo.vw_EntryDetails AS e
      WHERE e.ChargeType = 'Regular') AS wd
ORDER BY dbo.fn_SampleNumber(CONCAT('impossible|', wd.EmployeeNumber, '|', DATEDIFF(DAY, @HistoryStart, wd.WorkDate)), 1000000),
         wd.EmployeeId, wd.WorkDate;

UPDATE e
SET e.Hours = e.Hours + 10
FROM dbo.TimesheetEntries AS e
JOIN (SELECT d.EntryId,
             ROW_NUMBER() OVER (PARTITION BY d.EmployeeId, d.WorkDate ORDER BY d.Hours DESC, d.EntryId) AS SizeRank
      FROM dbo.vw_EntryDetails AS d
      JOIN #ImpossibleDays AS im ON im.EmployeeId = d.EmployeeId AND im.WorkDate = d.WorkDate
      WHERE d.ChargeType = 'Regular') AS biggest
    ON biggest.EntryId = e.EntryId AND biggest.SizeRank = 1;

INSERT INTO dbo.SeededErrors (RuleCode, EmployeeId, WorkDate, Note)
SELECT 'ImpossibleDay', im.EmployeeId, im.WorkDate, '10 hours added to one line, pushing the day over 16 hours'
FROM #ImpossibleDays AS im
ORDER BY im.WorkDate, im.EmployeeId;

--------------------------------------------------------------------------
-- The lines the remaining mistakes may be planted on
--------------------------------------------------------------------------
-- Client work only, four hours or less, and not on one of the impossible
-- days (those days are left alone so they test one thing).
SELECT d.EntryId, d.EmployeeId, d.EmployeeNumber, d.ProjectId, d.LaborCode, d.WorkDate, d.Hours,
       DATEDIFF(DAY, @HistoryStart, d.WorkDate) / 7 + 1 AS WeekNumber
INTO #Eligible
FROM dbo.vw_EntryDetails AS d
WHERE d.ChargeType = 'Regular'
  AND d.Hours <= 4
  AND NOT EXISTS (SELECT 1 FROM #ImpossibleDays AS im
                  WHERE im.EmployeeId = d.EmployeeId AND im.WorkDate = d.WorkDate);

CREATE TABLE #Picked (EntryId INT NOT NULL PRIMARY KEY);

--------------------------------------------------------------------------
-- LateEntry: 25 lines entered 8 to 21 days after the work date
--------------------------------------------------------------------------
-- Only weeks 1 to 5 are used, so that even the latest entry time is still in
-- the past.
INSERT INTO #Picked (EntryId)
SELECT TOP (25) el.EntryId
FROM #Eligible AS el
WHERE el.WeekNumber <= 5
  AND NOT EXISTS (SELECT 1 FROM dbo.SeededErrors AS s WHERE s.EntryId = el.EntryId)
ORDER BY dbo.fn_SampleNumber(CONCAT('late|', el.EntryId), 1000000), el.EntryId;

UPDATE e
SET e.EnteredAt = DATEADD(MINUTE,
                          600 + dbo.fn_SampleNumber(CONCAT('lateminute|', e.EntryId), 240),
                          CAST(DATEADD(DAY, 8 + dbo.fn_SampleNumber(CONCAT('latedays|', e.EntryId), 14), e.WorkDate) AS DATETIME2(0)))
FROM dbo.TimesheetEntries AS e
JOIN #Picked AS p ON p.EntryId = e.EntryId;

INSERT INTO dbo.SeededErrors (RuleCode, EntryId, Note)
SELECT 'LateEntry', p.EntryId, 'Entered-at time moved to 8-21 days after the work date'
FROM #Picked AS p
ORDER BY p.EntryId;

DELETE FROM #Picked;

--------------------------------------------------------------------------
-- RateMismatch: 20 lines charged under the wrong labor code
--------------------------------------------------------------------------
-- Every clean line uses the labor code from the employee's assignment on
-- that project. These 20 are switched to a different code, which changes the
-- billing rate.
INSERT INTO #Picked (EntryId)
SELECT TOP (20) el.EntryId
FROM #Eligible AS el
WHERE NOT EXISTS (SELECT 1 FROM dbo.SeededErrors AS s WHERE s.EntryId = el.EntryId)
ORDER BY dbo.fn_SampleNumber(CONCAT('rate|', el.EntryId), 1000000), el.EntryId;

UPDATE e
SET e.LaborCodeId = wrong.LaborCodeId
FROM dbo.TimesheetEntries AS e
JOIN #Picked AS p ON p.EntryId = e.EntryId
JOIN dbo.LaborCodes AS current_code ON current_code.LaborCodeId = e.LaborCodeId
JOIN dbo.LaborCodes AS wrong
    ON wrong.Code = CASE current_code.Code
                        WHEN 'PRIN' THEN 'SENG'
                        WHEN 'SENG' THEN 'PRIN'
                        WHEN 'PENG' THEN 'SENG'
                        WHEN 'EIT'  THEN 'PENG'
                        WHEN 'STEC' THEN 'PENG'
                        WHEN 'TECH' THEN 'STEC'
                        WHEN 'FLD'  THEN 'STEC'
                        WHEN 'ADMN' THEN 'TECH'
                    END;

INSERT INTO dbo.SeededErrors (RuleCode, EntryId, Note)
SELECT 'RateMismatch', p.EntryId, 'Labor code changed so it no longer matches the project assignment'
FROM #Picked AS p
ORDER BY p.EntryId;

DELETE FROM #Picked;

--------------------------------------------------------------------------
-- OutOfPattern: 20 lines moved to a project the employee is not assigned to
--------------------------------------------------------------------------
INSERT INTO #Picked (EntryId)
SELECT TOP (20) el.EntryId
FROM #Eligible AS el
WHERE NOT EXISTS (SELECT 1 FROM dbo.SeededErrors AS s WHERE s.EntryId = el.EntryId)
ORDER BY dbo.fn_SampleNumber(CONCAT('pattern|', el.EntryId), 1000000), el.EntryId;

-- The line goes to an open client project the employee has no assignment on,
-- on that project's first open phase, task 010. The phase is open today, so
-- it was open on the work date too, and the ClosedPhase rule stays out of it.
UPDATE e
SET e.ProjectId = target.ProjectId,
    e.PhaseId   = target.PhaseId,
    e.TaskId    = target.TaskId
FROM dbo.TimesheetEntries AS e
JOIN #Picked AS p ON p.EntryId = e.EntryId
CROSS APPLY
    (SELECT TOP (1) pr.ProjectId, ph.PhaseId, t.TaskId
     FROM dbo.Projects AS pr
     CROSS APPLY (SELECT TOP (1) x.PhaseId
                  FROM dbo.Phases AS x
                  WHERE x.ProjectId = pr.ProjectId AND x.Status = 'Open'
                  ORDER BY x.PhaseCode) AS ph
     JOIN dbo.Tasks AS t ON t.PhaseId = ph.PhaseId AND t.TaskCode = '010'
     WHERE pr.ChargeType = 'Regular'
       AND pr.Status = 'Open'
       AND NOT EXISTS (SELECT 1 FROM dbo.ProjectAssignments AS pa
                       WHERE pa.ProjectId = pr.ProjectId AND pa.EmployeeId = e.EmployeeId)
     ORDER BY dbo.fn_SampleNumber(CONCAT('target|', e.EntryId, '|', pr.ProjectNumber), 1000000), pr.ProjectNumber
    ) AS target;

INSERT INTO dbo.SeededErrors (RuleCode, EntryId, Note)
SELECT 'OutOfPattern', p.EntryId, 'Line moved to a project the employee is not assigned to'
FROM #Picked AS p
ORDER BY p.EntryId;

DELETE FROM #Picked;

--------------------------------------------------------------------------
-- BlankComment: 20 billable lines with the comment removed
--------------------------------------------------------------------------
-- Three kinds of "blank" on purpose: NULL, an empty string, and spaces only.
-- A rule that only checks for NULL will miss two thirds of these.
INSERT INTO #Picked (EntryId)
SELECT TOP (20) el.EntryId
FROM #Eligible AS el
WHERE NOT EXISTS (SELECT 1 FROM dbo.SeededErrors AS s WHERE s.EntryId = el.EntryId)
ORDER BY dbo.fn_SampleNumber(CONCAT('blank|', el.EntryId), 1000000), el.EntryId;

UPDATE e
SET e.Comment = CASE dbo.fn_SampleNumber(CONCAT('blankkind|', e.EntryId), 3)
                    WHEN 0 THEN NULL
                    WHEN 1 THEN ''
                    ELSE '   '
                END
FROM dbo.TimesheetEntries AS e
JOIN #Picked AS p ON p.EntryId = e.EntryId;

INSERT INTO dbo.SeededErrors (RuleCode, EntryId, Note)
SELECT 'BlankComment', p.EntryId, 'Comment removed from a billable line'
FROM #Picked AS p
ORDER BY p.EntryId;

DELETE FROM #Picked;

--------------------------------------------------------------------------
-- Duplicate: an exact copy of 30 existing lines
--------------------------------------------------------------------------
-- Three hours or less, and at most one copy per employee per day, so the
-- extra hours never push a day over 16 and set off ImpossibleDay as well.
INSERT INTO #Picked (EntryId)
SELECT TOP (30) c.EntryId
FROM (SELECT el.EntryId,
             ROW_NUMBER() OVER (PARTITION BY el.EmployeeId, el.WorkDate
                                ORDER BY dbo.fn_SampleNumber(CONCAT('copy|', el.EntryId), 1000000), el.EntryId) AS RankInDay
      FROM #Eligible AS el
      WHERE el.Hours <= 3
        AND NOT EXISTS (SELECT 1 FROM dbo.SeededErrors AS s WHERE s.EntryId = el.EntryId)) AS c
WHERE c.RankInDay = 1
ORDER BY dbo.fn_SampleNumber(CONCAT('duplicate|', c.EntryId), 1000000), c.EntryId;

-- OUTPUT hands back the EntryId of each new copy. It cannot write straight
-- into SeededErrors (SQL Server does not allow that for a table with foreign
-- keys), so the new IDs go to a temporary table first.
CREATE TABLE #NewEntryIds (EntryId INT NOT NULL PRIMARY KEY);

INSERT INTO dbo.TimesheetEntries
    (EmployeeId, ProjectId, PhaseId, TaskId, LaborCodeId, WorkDate, Hours, Comment, EnteredAt, Source, Status)
OUTPUT inserted.EntryId INTO #NewEntryIds (EntryId)
SELECT e.EmployeeId, e.ProjectId, e.PhaseId, e.TaskId, e.LaborCodeId, e.WorkDate, e.Hours, e.Comment,
       -- saved again a few minutes after the original
       DATEADD(MINUTE, 2 + dbo.fn_SampleNumber(CONCAT('copyminute|', e.EntryId), 20), e.EnteredAt),
       e.Source, e.Status
FROM dbo.TimesheetEntries AS e
JOIN #Picked AS p ON p.EntryId = e.EntryId
ORDER BY e.EntryId;

INSERT INTO dbo.SeededErrors (RuleCode, EntryId, Note)
SELECT 'Duplicate', n.EntryId, 'Exact copy of an existing line (same employee, task, date and hours)'
FROM #NewEntryIds AS n
ORDER BY n.EntryId;

DELETE FROM #Picked;
DELETE FROM #NewEntryIds;

--------------------------------------------------------------------------
-- ClosedPhase: 25 lines added to a phase after it closed
--------------------------------------------------------------------------
-- Ten phases close during the history (two of them because the whole project
-- closed). For each, someone on the project team logs a little more time in
-- the two weeks after the closing date, as people do out of habit.
--
-- The employee must be working that day (so a planted missing day stays
-- empty) and gets at most one of these per day.
SELECT
    ph.PhaseId, ph.ProjectId, pa.EmployeeId, pa.LaborCodeId, emp.EmployeeNumber, wd.WorkDate,
    ROW_NUMBER() OVER (PARTITION BY ph.PhaseId
                       ORDER BY dbo.fn_SampleNumber(CONCAT('closed|', emp.EmployeeNumber, '|', ph.PhaseId, '|',
                                                           DATEDIFF(DAY, @HistoryStart, wd.WorkDate)), 1000000)) AS RankInPhase,
    ROW_NUMBER() OVER (PARTITION BY pa.EmployeeId, wd.WorkDate
                       ORDER BY dbo.fn_SampleNumber(CONCAT('closedday|', emp.EmployeeNumber, '|', ph.PhaseId), 1000000)) AS RankInDay
INTO #ClosedCandidates
FROM dbo.Phases AS ph
JOIN dbo.ProjectAssignments AS pa ON pa.ProjectId = ph.ProjectId
JOIN dbo.Employees AS emp ON emp.EmployeeId = pa.EmployeeId
JOIN (SELECT DISTINCT d.EmployeeId, d.WorkDate
      FROM dbo.vw_EntryDetails AS d
      WHERE d.ChargeType = 'Regular') AS wd
    ON wd.EmployeeId = pa.EmployeeId
   AND wd.WorkDate >  ph.ClosedDate
   AND wd.WorkDate <= DATEADD(DAY, 14, ph.ClosedDate)
WHERE ph.ClosedDate >= @HistoryStart
  AND NOT EXISTS (SELECT 1 FROM #ImpossibleDays AS im
                  WHERE im.EmployeeId = pa.EmployeeId AND im.WorkDate = wd.WorkDate);

INSERT INTO dbo.TimesheetEntries
    (EmployeeId, ProjectId, PhaseId, TaskId, LaborCodeId, WorkDate, Hours, Comment, EnteredAt, Source, Status)
OUTPUT inserted.EntryId INTO #NewEntryIds (EntryId)
SELECT TOP (25)
    c.EmployeeId, c.ProjectId, c.PhaseId, t.TaskId, c.LaborCodeId, c.WorkDate,
    1.0 + 0.5 * dbo.fn_SampleNumber(CONCAT('closedhours|', c.EmployeeNumber, '|', c.PhaseId), 4),   -- 1.0 to 2.5 hours
    CASE dbo.fn_SampleNumber(CONCAT('closedphrase|', c.EmployeeNumber, '|', c.PhaseId), 4)
        WHEN 0 THEN 'Final revisions'
        WHEN 1 THEN 'Follow-up with client'
        WHEN 2 THEN 'Close-out items'
        ELSE 'Filing and record drawings'
    END,
    DATEADD(MINUTE, 1000, CAST(c.WorkDate AS DATETIME2(0))),   -- 4:40 pm the same day
    'Manual',
    CASE WHEN DATEDIFF(DAY, @HistoryStart, c.WorkDate) / 7 + 1 <= 6 THEN 'Approved' ELSE 'Submitted' END
FROM #ClosedCandidates AS c
JOIN (SELECT TaskId, PhaseId,
             ROW_NUMBER() OVER (PARTITION BY PhaseId ORDER BY TaskCode) - 1 AS TaskIndex
      FROM dbo.Tasks) AS t
    ON t.PhaseId = c.PhaseId
   AND t.TaskIndex = dbo.fn_SampleNumber(CONCAT('closedtask|', c.EmployeeNumber, '|', c.PhaseId), 4)
WHERE c.RankInDay = 1
-- RankInPhase first, so the 25 are shared out across the ten phases
-- instead of all landing on one.
ORDER BY c.RankInPhase, c.PhaseId;

INSERT INTO dbo.SeededErrors (RuleCode, EntryId, Note)
SELECT 'ClosedPhase', n.EntryId, 'Hours added to a phase or project after its closing date'
FROM #NewEntryIds AS n
ORDER BY n.EntryId;

DROP TABLE #MissingDays;
DROP TABLE #ImpossibleDays;
DROP TABLE #Eligible;
DROP TABLE #Picked;
DROP TABLE #NewEntryIds;
DROP TABLE #ClosedCandidates;
GO
