/*
    103_seed_timesheets.sql

    Eight weeks of clean timesheets (about 4,800 lines) and the calendar
    events that go with them, plus calendar events for the sample week.

    Nothing in this file is wrong on purpose. Every line here is on a project
    the employee is assigned to, on an open phase, under the right labor code,
    with a comment, entered within two days. The mistakes are planted
    afterwards by 104_seed_errors.sql.

    How a day is built:
      1. Each employee gets each weekday. A few days are time off instead.
      2. A working day is split into 4 to 6 lines using one of 12 typical
         "day shapes" (for example 3.0 + 2.0 + 1.5 + 1.0 hours).
      3. Each line is given to one of the projects the employee is focused on
         that week, on that project's current phase.
      4. The last line of some days goes to General Office instead (staff
         meeting on Mondays, training, administration).
*/

DECLARE @SampleWeekStart DATE = dbo.fn_SampleWeekStart();
DECLARE @HistoryStart    DATE = DATEADD(WEEK, -8, @SampleWeekStart);

--------------------------------------------------------------------------
-- 1. The 40 weekdays of history
--------------------------------------------------------------------------
-- Ontario statutory holidays through 2027. On these days everyone gets a
-- Statutory Holiday line instead of project work.
DECLARE @Holidays TABLE (HolidayDate DATE PRIMARY KEY);
INSERT INTO @Holidays (HolidayDate)
VALUES ('2026-10-12'), ('2026-12-25'), ('2026-12-28'), ('2027-01-01'),
       ('2027-02-15'), ('2027-03-26'), ('2027-05-24'), ('2027-07-01'),
       ('2027-08-02'), ('2027-09-06'), ('2027-10-11'), ('2027-12-27'),
       ('2027-12-28');

CREATE TABLE #Days
(
    WorkDate   DATE NOT NULL PRIMARY KEY,
    WeekNumber INT  NOT NULL,   -- 1 (oldest) to 8 (last week)
    DayIndex   INT  NOT NULL,   -- 0 = Monday ... 4 = Friday
    IsHoliday  BIT  NOT NULL
);

INSERT INTO #Days (WorkDate, WeekNumber, DayIndex, IsHoliday)
SELECT
    DATEADD(DAY, w.n * 7 + d.n, @HistoryStart),
    w.n + 1,
    d.n,
    CASE WHEN h.HolidayDate IS NULL THEN 0 ELSE 1 END
FROM (VALUES (0), (1), (2), (3), (4), (5), (6), (7)) AS w (n)
CROSS JOIN (VALUES (0), (1), (2), (3), (4)) AS d (n)
LEFT JOIN @Holidays AS h ON h.HolidayDate = DATEADD(DAY, w.n * 7 + d.n, @HistoryStart);

--------------------------------------------------------------------------
-- 2. The 12 day shapes: how a day's hours split across its lines
--------------------------------------------------------------------------
CREATE TABLE #DayShapes
(
    ShapeId    INT          NOT NULL,
    LineNumber INT          NOT NULL,   -- 1 = the biggest block of the day
    Hours      DECIMAL(5,2) NOT NULL,
    PRIMARY KEY (ShapeId, LineNumber)
);

INSERT INTO #DayShapes (ShapeId, LineNumber, Hours)
VALUES
    -- four lines
    (1, 1, 3.0), (1, 2, 2.0), (1, 3, 1.5), (1, 4, 1.0),                               -- 7.5
    (2, 1, 2.5), (2, 2, 2.5), (2, 3, 1.5), (2, 4, 1.0),                               -- 7.5
    (3, 1, 4.0), (3, 2, 1.5), (3, 3, 1.0), (3, 4, 1.0),                               -- 7.5
    (4, 1, 3.5), (4, 2, 2.0), (4, 3, 1.5), (4, 4, 1.0),                               -- 8.0
    -- five lines
    (5, 1, 2.5), (5, 2, 2.0), (5, 3, 1.5), (5, 4, 1.0), (5, 5, 0.5),                  -- 7.5
    (6, 1, 3.0), (6, 2, 1.5), (6, 3, 1.5), (6, 4, 1.0), (6, 5, 0.5),                  -- 7.5
    (7, 1, 2.0), (7, 2, 2.0), (7, 3, 1.5), (7, 4, 1.0), (7, 5, 1.0),                  -- 7.5
    (8, 1, 3.0), (8, 2, 2.0), (8, 3, 1.5), (8, 4, 1.0), (8, 5, 1.0),                  -- 8.5
    -- six lines
    (9,  1, 2.0), (9,  2, 1.5), (9,  3, 1.5), (9,  4, 1.0), (9,  5, 1.0), (9,  6, 0.5),   -- 7.5
    (10, 1, 2.5), (10, 2, 1.5), (10, 3, 1.0), (10, 4, 1.0), (10, 5, 1.0), (10, 6, 0.5),   -- 7.5
    (11, 1, 3.0), (11, 2, 1.5), (11, 3, 1.0), (11, 4, 1.0), (11, 5, 0.5), (11, 6, 0.5),   -- 7.5
    (12, 1, 2.5), (12, 2, 2.0), (12, 3, 1.5), (12, 4, 1.0), (12, 5, 1.0), (12, 6, 1.0);   -- 9.0

--------------------------------------------------------------------------
-- 3. One row per employee per weekday: working, absent or holiday
--------------------------------------------------------------------------
SELECT
    e.EmployeeId,
    e.EmployeeNumber,
    e.DefaultLaborCodeId,
    lc.Code AS RoleCode,
    d.WorkDate,
    d.WeekNumber,
    d.DayIndex,
    CASE WHEN d.IsHoliday = 1 THEN 'Holiday'
         -- About 4 days in 100 are a day off.
         WHEN dbo.fn_SampleNumber(CONCAT('absent|', e.EmployeeNumber, '|', d.WeekNumber, '|', d.DayIndex), 100) < 4 THEN 'Absent'
         ELSE 'Work'
    END AS DayKind,
    dbo.fn_SampleNumber(CONCAT('shape|', e.EmployeeNumber, '|', d.WeekNumber, '|', d.DayIndex), 12) + 1 AS ShapeId,
    -- People fill in the whole day at once, so the delay is per day:
    -- 0-6 = same afternoon, 7-8 = next morning, 9 = two days later.
    dbo.fn_SampleNumber(CONCAT('entered|', e.EmployeeNumber, '|', d.WeekNumber, '|', d.DayIndex), 10) AS EnteredPick,
    dbo.fn_SampleNumber(CONCAT('minutes|', e.EmployeeNumber, '|', d.WeekNumber, '|', d.DayIndex), 90) AS EnteredMinutes
INTO #EmployeeDays
FROM dbo.Employees AS e
JOIN dbo.LaborCodes AS lc ON lc.LaborCodeId = e.DefaultLaborCodeId
CROSS JOIN #Days AS d;

--------------------------------------------------------------------------
-- 4. The projects each employee can work on each day
--------------------------------------------------------------------------
-- A project counts if the employee is assigned to it and it is still open on
-- that day. The phase used is the project's current one: the first phase
-- that has not closed yet.
--
-- FocusRank orders an employee's projects for the week. The order comes from
-- fn_SampleNumber, so it changes from week to week but not from day to day,
-- which is how real work goes: a few projects get most of the week.
SELECT
    ed.EmployeeId,
    ed.WorkDate,
    pa.ProjectId,
    pa.LaborCodeId,
    cur.PhaseId,
    ROW_NUMBER() OVER (PARTITION BY ed.EmployeeId, ed.WorkDate
                       ORDER BY dbo.fn_SampleNumber(CONCAT('focus|', ed.EmployeeNumber, '|', ed.WeekNumber, '|', pr.ProjectNumber), 1000),
                                pr.ProjectNumber) AS FocusRank,
    -- Which of the phase's four tasks this employee works on this week.
    dbo.fn_SampleNumber(CONCAT('task|', ed.EmployeeNumber, '|', ed.WeekNumber, '|', pr.ProjectNumber), 4) AS TaskOffset
INTO #Available
FROM #EmployeeDays AS ed
JOIN dbo.ProjectAssignments AS pa ON pa.EmployeeId = ed.EmployeeId
JOIN dbo.Projects AS pr
    ON pr.ProjectId = pa.ProjectId
   AND (pr.ClosedDate IS NULL OR pr.ClosedDate >= ed.WorkDate)
CROSS APPLY
    (SELECT TOP (1) ph.PhaseId
     FROM dbo.Phases AS ph
     WHERE ph.ProjectId = pr.ProjectId
       AND (ph.ClosedDate IS NULL OR ph.ClosedDate >= ed.WorkDate)
     ORDER BY ph.PhaseCode) AS cur
WHERE ed.DayKind = 'Work';

-- Keep at most five focus projects per day, and note how many there are.
SELECT a.*, COUNT(*) OVER (PARTITION BY a.EmployeeId, a.WorkDate) AS FocusCount
INTO #Focus
FROM #Available AS a
WHERE a.FocusRank <= 5;

-- Number each phase's tasks 1 to 4 in task-code order.
SELECT t.TaskId, t.PhaseId, t.TaskCode,
       ROW_NUMBER() OVER (PARTITION BY t.PhaseId ORDER BY t.TaskCode) AS TaskSeq
INTO #TaskSeq
FROM dbo.Tasks AS t;

--------------------------------------------------------------------------
-- 5. Split each working day into lines and decide which are overhead
--------------------------------------------------------------------------
SELECT
    ed.EmployeeId,
    ed.EmployeeNumber,
    ed.DefaultLaborCodeId,
    ed.RoleCode,
    ed.WorkDate,
    ed.WeekNumber,
    ed.DayIndex,
    ed.EnteredPick,
    ed.EnteredMinutes,
    s.LineNumber,
    s.Hours,
    CASE
        -- The last (smallest) line of the day: the Monday staff meeting for
        -- everyone, and on other days a share that depends on the role.
        WHEN s.LineNumber = shape.LineCount AND ed.DayIndex = 0 THEN '010'
        WHEN s.LineNumber = shape.LineCount
             AND dbo.fn_SampleNumber(CONCAT('overhead|', ed.EmployeeNumber, '|', ed.WeekNumber, '|', ed.DayIndex), 100)
                 < CASE ed.RoleCode WHEN 'ADMN' THEN 80 WHEN 'PRIN' THEN 45 WHEN 'SENG' THEN 20 ELSE 8 END
            THEN CASE WHEN dbo.fn_SampleNumber(CONCAT('ohtask|', ed.EmployeeNumber, '|', ed.WeekNumber, '|', ed.DayIndex), 2) = 0
                      THEN '020' ELSE '040' END
        -- Principals and the administrator also spend a second block on
        -- proposals most days.
        WHEN s.LineNumber = 2 AND ed.RoleCode IN ('PRIN', 'ADMN')
             AND dbo.fn_SampleNumber(CONCAT('proposals|', ed.EmployeeNumber, '|', ed.WeekNumber, '|', ed.DayIndex), 100)
                 < CASE ed.RoleCode WHEN 'ADMN' THEN 85 ELSE 50 END
            THEN '030'
    END AS OverheadTaskCode   -- NULL = a project line
INTO #Lines
FROM #EmployeeDays AS ed
JOIN #DayShapes AS s ON s.ShapeId = ed.ShapeId
JOIN (SELECT ShapeId, COUNT(*) AS LineCount FROM #DayShapes GROUP BY ShapeId) AS shape
    ON shape.ShapeId = ed.ShapeId
WHERE ed.DayKind = 'Work';

--------------------------------------------------------------------------
-- 6. Collect every new line in one staging table
--------------------------------------------------------------------------
CREATE TABLE #NewEntries
(
    EmployeeId   INT           NOT NULL,
    ProjectId    INT           NOT NULL,
    PhaseId      INT           NOT NULL,
    TaskId       INT           NOT NULL,
    LaborCodeId  INT           NOT NULL,
    WorkDate     DATE          NOT NULL,
    Hours        DECIMAL(5,2)  NOT NULL,
    Comment      NVARCHAR(400) NOT NULL,
    EnteredPick  INT           NOT NULL,
    EnteredMinutes INT         NOT NULL,
    WeekNumber   INT           NOT NULL,
    LineNumber   INT           NOT NULL
);

DECLARE @Phrases TABLE (PhraseNumber INT PRIMARY KEY, Phrase NVARCHAR(100));
INSERT INTO @Phrases (PhraseNumber, Phrase)
VALUES (0, 'Drawing updates'),
       (1, 'Design calculations'),
       (2, 'Addressed review comments'),
       (3, 'Coordination with client'),
       (4, 'Markups and revisions'),
       (5, 'Quantity take-off'),
       (6, 'Internal QA review'),
       (7, 'Site notes written up'),
       (8, 'Prepared submission package'),
       (9, 'Design review with project manager');

-- 6a. Project lines.
-- A day's lines are dealt across the focus projects in turn. DayIndex shifts
-- the starting point so the biggest block is not on the same project every
-- day. If a day has more lines than focus projects, the dealing wraps round,
-- and "Visit" (0, 1, 2) moves the second and third visit to a different task
-- so the same task never appears twice on one day.
INSERT INTO #NewEntries
    (EmployeeId, ProjectId, PhaseId, TaskId, LaborCodeId, WorkDate, Hours, Comment,
     EnteredPick, EnteredMinutes, WeekNumber, LineNumber)
SELECT
    l.EmployeeId, f.ProjectId, f.PhaseId, ts.TaskId, f.LaborCodeId, l.WorkDate, l.Hours, p.Phrase,
    l.EnteredPick, l.EnteredMinutes, l.WeekNumber, l.LineNumber
FROM #Lines AS l
JOIN #Focus AS f
    ON f.EmployeeId = l.EmployeeId
   AND f.WorkDate = l.WorkDate
   AND f.FocusRank = ((l.LineNumber - 1 + l.DayIndex) % f.FocusCount) + 1
JOIN #TaskSeq AS ts
    ON ts.PhaseId = f.PhaseId
   AND ts.TaskSeq = ((f.TaskOffset + (l.LineNumber - 1) / f.FocusCount) % 4) + 1
JOIN @Phrases AS p
    ON p.PhraseNumber = dbo.fn_SampleNumber(CONCAT('phrase|', l.EmployeeNumber, '|', l.WeekNumber, '|', l.DayIndex, '|', l.LineNumber), 10)
WHERE l.OverheadTaskCode IS NULL;

-- 6b. General Office lines. The comment is simply the task name.
INSERT INTO #NewEntries
    (EmployeeId, ProjectId, PhaseId, TaskId, LaborCodeId, WorkDate, Hours, Comment,
     EnteredPick, EnteredMinutes, WeekNumber, LineNumber)
SELECT
    l.EmployeeId, ph.ProjectId, ph.PhaseId, t.TaskId, l.DefaultLaborCodeId, l.WorkDate, l.Hours, t.TaskName,
    l.EnteredPick, l.EnteredMinutes, l.WeekNumber, l.LineNumber
FROM #Lines AS l
JOIN dbo.Projects AS pr ON pr.ProjectNumber = '00-001'
JOIN dbo.Phases   AS ph ON ph.ProjectId = pr.ProjectId
JOIN dbo.Tasks    AS t  ON t.PhaseId = ph.PhaseId AND t.TaskCode = l.OverheadTaskCode
WHERE l.OverheadTaskCode IS NOT NULL;

-- 6c. Time off: one 7.5-hour line on the Time Off project. This is how an
-- absence is recorded, so a day off is not mistaken for a missing timesheet.
INSERT INTO #NewEntries
    (EmployeeId, ProjectId, PhaseId, TaskId, LaborCodeId, WorkDate, Hours, Comment,
     EnteredPick, EnteredMinutes, WeekNumber, LineNumber)
SELECT
    ed.EmployeeId, ph.ProjectId, ph.PhaseId, t.TaskId, ed.DefaultLaborCodeId, ed.WorkDate, 7.5, t.TaskName,
    ed.EnteredPick, ed.EnteredMinutes, ed.WeekNumber, 1
FROM #EmployeeDays AS ed
JOIN dbo.Projects AS pr ON pr.ProjectNumber = '00-002'
JOIN dbo.Phases   AS ph ON ph.ProjectId = pr.ProjectId
JOIN dbo.Tasks    AS t
    ON t.PhaseId = ph.PhaseId
   AND t.TaskCode = CASE WHEN ed.DayKind = 'Holiday' THEN '030'
                         WHEN dbo.fn_SampleNumber(CONCAT('sick|', ed.EmployeeNumber, '|', ed.WeekNumber, '|', ed.DayIndex), 3) = 0 THEN '020'
                         ELSE '010'
                    END
WHERE ed.DayKind <> 'Work';

--------------------------------------------------------------------------
-- 7. Write the timesheet lines
--------------------------------------------------------------------------
-- Weeks 1 to 6 have been approved by the project managers. Weeks 7 and 8 are
-- submitted and still waiting for approval.
INSERT INTO dbo.TimesheetEntries
    (EmployeeId, ProjectId, PhaseId, TaskId, LaborCodeId, WorkDate, Hours, Comment, EnteredAt, Source, Status)
SELECT
    n.EmployeeId, n.ProjectId, n.PhaseId, n.TaskId, n.LaborCodeId, n.WorkDate, n.Hours, n.Comment,
    CASE WHEN n.EnteredPick <= 6   -- same afternoon, from 4:30 pm
            THEN DATEADD(MINUTE, 990 + n.EnteredMinutes, CAST(n.WorkDate AS DATETIME2(0)))
         WHEN n.EnteredPick <= 8   -- next morning, from 8:15 am
            THEN DATEADD(MINUTE, 1440 + 495 + n.EnteredMinutes, CAST(n.WorkDate AS DATETIME2(0)))
         ELSE                      -- two days later, from 9:00 am
                 DATEADD(MINUTE, 2880 + 540 + n.EnteredMinutes, CAST(n.WorkDate AS DATETIME2(0)))
    END,
    'Manual',
    CASE WHEN n.WeekNumber <= 6 THEN 'Approved' ELSE 'Submitted' END
FROM #NewEntries AS n
ORDER BY n.WorkDate, n.EmployeeId, n.LineNumber;   -- so EntryId runs in date order

--------------------------------------------------------------------------
-- 8. Calendar events for the eight weeks of history
--------------------------------------------------------------------------
DECLARE @EventPhrases TABLE (PhraseNumber INT PRIMARY KEY, Phrase NVARCHAR(100));
INSERT INTO @EventPhrases (PhraseNumber, Phrase)
VALUES (0, 'Design coordination meeting'),
       (1, 'Client progress call'),
       (2, 'Site visit'),
       (3, 'Review meeting with municipality'),
       (4, 'Project team meeting'),
       (5, 'Internal design review');

-- 8a. About half of the "Project Management and Meetings" lines (task 090)
-- of three hours or less get a matching calendar event, at most two a day.
-- The first starts between 9:00 and 10:00, the second between 1:00 and 2:00,
-- so they never overlap.
SELECT
    e.EntryId, e.EmployeeId, e.ProjectId, e.WorkDate, e.Hours,
    CONCAT(pr.ProjectNumber, ' ', ep.Phrase) AS Subject,
    ep.Phrase,
    ROW_NUMBER() OVER (PARTITION BY e.EmployeeId, e.WorkDate ORDER BY e.EntryId) AS SlotNumber,
    dbo.fn_SampleNumber(CONCAT('start|', e.EntryId), 3) * 30 AS StartShiftMinutes
INTO #EventEntries
FROM dbo.TimesheetEntries AS e
JOIN dbo.Tasks    AS t  ON t.TaskId = e.TaskId AND t.TaskCode = '090'
JOIN dbo.Projects AS pr ON pr.ProjectId = e.ProjectId AND pr.ChargeType = 'Regular'
JOIN @EventPhrases AS ep
    ON ep.PhraseNumber = dbo.fn_SampleNumber(CONCAT('event|', e.EntryId), 6)
WHERE e.Hours <= 3
  AND dbo.fn_SampleNumber(CONCAT('hasevent|', e.EntryId), 2) = 0;

INSERT INTO dbo.CalendarEvents (EmployeeId, Subject, StartsAt, EndsAt, ProjectId)
SELECT
    ee.EmployeeId,
    ee.Subject,
    start.StartsAt,
    DATEADD(MINUTE, CAST(ee.Hours * 60 AS INT), start.StartsAt),
    ee.ProjectId
FROM #EventEntries AS ee
CROSS APPLY
    (SELECT DATEADD(MINUTE,
                    CASE ee.SlotNumber WHEN 1 THEN 540 ELSE 780 END + ee.StartShiftMinutes,
                    CAST(ee.WorkDate AS DATETIME2(0))) AS StartsAt) AS start
WHERE ee.SlotNumber <= 2
ORDER BY ee.WorkDate, ee.EmployeeId, ee.SlotNumber;

-- The timesheet comment for those lines is what the meeting was.
UPDATE e
SET e.Comment = ee.Phrase
FROM dbo.TimesheetEntries AS e
JOIN #EventEntries AS ee ON ee.EntryId = e.EntryId
WHERE ee.SlotNumber <= 2;

-- 8b. The Monday staff meeting, and the odd personal appointment. These have
-- no project number in the subject, so ProjectId stays empty.
INSERT INTO dbo.CalendarEvents (EmployeeId, Subject, StartsAt, EndsAt, ProjectId)
SELECT ed.EmployeeId, 'Weekly staff meeting',
       DATEADD(MINUTE, 510, CAST(ed.WorkDate AS DATETIME2(0))),
       DATEADD(MINUTE, 540, CAST(ed.WorkDate AS DATETIME2(0))),
       NULL
FROM #EmployeeDays AS ed
WHERE ed.DayKind = 'Work' AND ed.DayIndex = 0
ORDER BY ed.WorkDate, ed.EmployeeId;

INSERT INTO dbo.CalendarEvents (EmployeeId, Subject, StartsAt, EndsAt, ProjectId)
SELECT ed.EmployeeId,
       CASE WHEN dbo.fn_SampleNumber(CONCAT('personal|', ed.EmployeeNumber, '|', ed.WeekNumber, '|', ed.DayIndex), 2) = 0
            THEN 'Dentist appointment' ELSE 'Lunch and learn' END,
       DATEADD(MINUTE, 720, CAST(ed.WorkDate AS DATETIME2(0))),
       DATEADD(MINUTE, 780, CAST(ed.WorkDate AS DATETIME2(0))),
       NULL
FROM #EmployeeDays AS ed
WHERE ed.DayKind = 'Work'
  AND dbo.fn_SampleNumber(CONCAT('haspersonal|', ed.EmployeeNumber, '|', ed.WeekNumber, '|', ed.DayIndex), 12) = 0
ORDER BY ed.WorkDate, ed.EmployeeId;

--------------------------------------------------------------------------
-- 9. Calendar events for the sample week (no timesheet lines yet)
--------------------------------------------------------------------------
-- Each employee gets three project meetings somewhere in the week, on
-- projects that are open and assigned to them. The Capture stage turns
-- these into suggested timesheet lines.
WITH OpenAssignments AS
(
    SELECT e.EmployeeId, e.EmployeeNumber, pr.ProjectId, pr.ProjectNumber,
           ROW_NUMBER() OVER (PARTITION BY e.EmployeeId
                              ORDER BY dbo.fn_SampleNumber(CONCAT('cal|', e.EmployeeNumber, '|', pr.ProjectNumber), 1000),
                                       pr.ProjectNumber) AS MeetingNumber
    FROM dbo.Employees AS e
    JOIN dbo.ProjectAssignments AS pa ON pa.EmployeeId = e.EmployeeId
    JOIN dbo.Projects AS pr ON pr.ProjectId = pa.ProjectId AND pr.Status = 'Open'
)
INSERT INTO dbo.CalendarEvents (EmployeeId, Subject, StartsAt, EndsAt, ProjectId)
SELECT
    oa.EmployeeId,
    CONCAT(oa.ProjectNumber, ' ', ep.Phrase),
    start.StartsAt,
    -- 60, 90 or 120 minutes long
    DATEADD(MINUTE, 60 + 30 * dbo.fn_SampleNumber(CONCAT('callen|', oa.EmployeeNumber, '|', oa.MeetingNumber), 3), start.StartsAt),
    oa.ProjectId
FROM OpenAssignments AS oa
JOIN @EventPhrases AS ep
    ON ep.PhraseNumber = dbo.fn_SampleNumber(CONCAT('calphrase|', oa.EmployeeNumber, '|', oa.MeetingNumber), 6)
CROSS APPLY
    (SELECT DATEADD(MINUTE,
                    -- meeting 1 at 9:30, meeting 2 at 1:00, meeting 3 at 3:30
                    CASE oa.MeetingNumber WHEN 1 THEN 570 WHEN 2 THEN 780 ELSE 930 END,
                    CAST(DATEADD(DAY,
                                 dbo.fn_SampleNumber(CONCAT('calday|', oa.EmployeeNumber, '|', oa.MeetingNumber), 5),
                                 @SampleWeekStart) AS DATETIME2(0))) AS StartsAt) AS start
WHERE oa.MeetingNumber <= 3
ORDER BY oa.EmployeeId, start.StartsAt;

INSERT INTO dbo.CalendarEvents (EmployeeId, Subject, StartsAt, EndsAt, ProjectId)
SELECT e.EmployeeId, 'Weekly staff meeting',
       DATEADD(MINUTE, 510, CAST(@SampleWeekStart AS DATETIME2(0))),
       DATEADD(MINUTE, 540, CAST(@SampleWeekStart AS DATETIME2(0))),
       NULL
FROM dbo.Employees AS e
ORDER BY e.EmployeeId;

DROP TABLE #Days;
DROP TABLE #DayShapes;
DROP TABLE #EmployeeDays;
DROP TABLE #Available;
DROP TABLE #Focus;
DROP TABLE #TaskSeq;
DROP TABLE #Lines;
DROP TABLE #NewEntries;
DROP TABLE #EventEntries;
GO
