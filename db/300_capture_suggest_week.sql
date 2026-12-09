/*
    300_capture_suggest_week.sql

    usp_SuggestWeek is the Capture stage. It pre-fills one week of timesheet
    for one employee (or for everyone) with Draft lines the employee only has
    to confirm.

    Where the suggestions come from:

      1. CALENDAR. Every calendar event in the week that names a project
         becomes a line for that day, with the length of the meeting as the
         hours. It goes on the project's current open phase, task 090
         (Project Management and Meetings), under the labor code from the
         employee's assignment.

      2. ASSIGNMENTS. Whatever is left of each weekday, up to a 7.5-hour day,
         is suggested on one task from last week's timesheet: the one the
         employee spent the most time on that same weekday, or failing that
         their biggest task of last week. Only tasks on projects the employee
         is still assigned to, on phases that are still open, are used, and
         the labor code comes from the assignment.

    That means a suggestion can never be on a closed phase, on a project the
    employee is not assigned to, or under the wrong labor code. Three of the
    nine audit rules cannot be triggered by a line that was simply confirmed.

    Safe to run again at any time: it removes its own earlier suggestions for
    the week first, and never touches a line the employee has confirmed.

    Example:
        EXEC dbo.usp_SuggestWeek @WeekStart = '2026-12-07';                    -- everyone
        EXEC dbo.usp_SuggestWeek @WeekStart = '2026-12-07', @EmployeeId = 12;  -- one person
*/
CREATE OR ALTER PROCEDURE dbo.usp_SuggestWeek
    @WeekStart  DATE,          -- the Monday of the week to fill
    @EmployeeId INT = NULL     -- NULL = every employee
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @WeekEnd     DATE         = DATEADD(DAY, 6, @WeekStart);
    DECLARE @StandardDay DECIMAL(5,2) = 7.5;

    ----------------------------------------------------------------------
    -- Step 1: clear earlier suggestions nobody has confirmed
    ----------------------------------------------------------------------
    -- Source 'Suggested' with Status 'Draft' is exactly "suggested and not
    -- yet confirmed". Lines a project manager sent back are Draft too, but
    -- usp_FixFlag marks those 'Manual', so they are left alone here.
    DELETE e
    FROM dbo.TimesheetEntries AS e
    WHERE e.Source = 'Suggested'
      AND e.Status = 'Draft'
      AND e.WorkDate BETWEEN @WeekStart AND @WeekEnd
      AND (@EmployeeId IS NULL OR e.EmployeeId = @EmployeeId);

    ----------------------------------------------------------------------
    -- Step 2: suggestions from calendar events
    ----------------------------------------------------------------------
    INSERT INTO dbo.TimesheetEntries
        (EmployeeId, ProjectId, PhaseId, TaskId, LaborCodeId, WorkDate, Hours, Comment, Source, SuggestedFrom, Status)
    SELECT
        ev.EmployeeId,
        ev.ProjectId,
        line.PhaseId,
        line.TaskId,
        -- Assigned to the project: use that labor code. Otherwise fall back
        -- to the employee's usual one.
        ISNULL(pa.LaborCodeId, emp.DefaultLaborCodeId),
        CAST(ev.StartsAt AS DATE),
        -- Length of the meeting, rounded to the nearest quarter hour. Two
        -- meetings on the same project on the same day become one line.
        SUM(ROUND(DATEDIFF(MINUTE, ev.StartsAt, ev.EndsAt) / 15.0, 0) * 0.25),
        LEFT(STRING_AGG(ev.Subject, '; '), 400),
        'Suggested',
        'Calendar',
        'Draft'
    FROM dbo.CalendarEvents AS ev
    JOIN dbo.Employees AS emp ON emp.EmployeeId = ev.EmployeeId
    JOIN dbo.Projects  AS pr  ON pr.ProjectId = ev.ProjectId AND pr.Status = 'Open'
    LEFT JOIN dbo.ProjectAssignments AS pa
        ON pa.ProjectId = ev.ProjectId AND pa.EmployeeId = ev.EmployeeId
    -- The line the hours go on: the project's first open phase, and in it
    -- task 090 if there is one, otherwise the first task.
    CROSS APPLY
        (SELECT TOP (1) t.PhaseId, t.TaskId
         FROM dbo.Phases AS ph
         JOIN dbo.Tasks  AS t ON t.PhaseId = ph.PhaseId
         WHERE ph.ProjectId = ev.ProjectId
           AND ph.Status = 'Open'
         ORDER BY ph.PhaseCode,
                  CASE WHEN t.TaskCode = '090' THEN 0 ELSE 1 END,
                  t.TaskCode) AS line
    WHERE ev.StartsAt >= @WeekStart
      AND ev.StartsAt <  DATEADD(DAY, 7, @WeekStart)
      AND (@EmployeeId IS NULL OR ev.EmployeeId = @EmployeeId)
      -- Ignore anything shorter than 8 minutes (it would round to zero) or
      -- longer than 12 hours (an all-day placeholder, not a meeting).
      AND DATEDIFF(MINUTE, ev.StartsAt, ev.EndsAt) BETWEEN 8 AND 720
      -- Do not suggest hours that are already on the timesheet.
      AND NOT EXISTS
          (SELECT 1
           FROM dbo.TimesheetEntries AS existing
           WHERE existing.EmployeeId = ev.EmployeeId
             AND existing.TaskId = line.TaskId
             AND existing.WorkDate = CAST(ev.StartsAt AS DATE))
    GROUP BY ev.EmployeeId, ev.ProjectId, line.PhaseId, line.TaskId,
             ISNULL(pa.LaborCodeId, emp.DefaultLaborCodeId), CAST(ev.StartsAt AS DATE);

    ----------------------------------------------------------------------
    -- Step 3: fill the rest of each weekday from assignments and last week
    ----------------------------------------------------------------------
    WITH WeekDays AS
    (
        SELECT DATEADD(DAY, d.n, @WeekStart) AS WorkDate
        FROM (VALUES (0), (1), (2), (3), (4)) AS d (n)   -- Monday to Friday
    ),
    HoursLeft AS
    (
        -- How much of a standard day is still unaccounted for, counting
        -- everything already on the timesheet (the calendar lines included).
        SELECT emp.EmployeeId, wd.WorkDate,
               @StandardDay - ISNULL(SUM(e.Hours), 0) AS Hours
        FROM dbo.Employees AS emp
        CROSS JOIN WeekDays AS wd
        LEFT JOIN dbo.TimesheetEntries AS e
            ON e.EmployeeId = emp.EmployeeId AND e.WorkDate = wd.WorkDate
        WHERE (@EmployeeId IS NULL OR emp.EmployeeId = @EmployeeId)
        GROUP BY emp.EmployeeId, wd.WorkDate
        HAVING @StandardDay - ISNULL(SUM(e.Hours), 0) > 0
    )
    INSERT INTO dbo.TimesheetEntries
        (EmployeeId, ProjectId, PhaseId, TaskId, LaborCodeId, WorkDate, Hours, Comment, Source, SuggestedFrom, Status)
    SELECT
        hl.EmployeeId, lastweek.ProjectId, lastweek.PhaseId, lastweek.TaskId, lastweek.LaborCodeId,
        hl.WorkDate, hl.Hours, lastweek.Comment,
        'Suggested', 'Assignment', 'Draft'
    FROM HoursLeft AS hl
    -- CROSS APPLY drops the day if nothing suitable is found, which is the
    -- right outcome: with nothing to go on, TimeCheck suggests nothing.
    CROSS APPLY
        (SELECT TOP (1) prev.ProjectId, prev.PhaseId, prev.TaskId, pa.LaborCodeId, prev.Comment
         FROM dbo.TimesheetEntries AS prev
         -- still assigned, and the labor code comes from the assignment
         JOIN dbo.ProjectAssignments AS pa
             ON pa.ProjectId = prev.ProjectId AND pa.EmployeeId = prev.EmployeeId
         JOIN dbo.Projects AS pr
             ON pr.ProjectId = prev.ProjectId AND pr.Status = 'Open' AND pr.ChargeType = 'Regular'
         JOIN dbo.Phases AS ph
             ON ph.PhaseId = prev.PhaseId AND ph.Status = 'Open'
         WHERE prev.EmployeeId = hl.EmployeeId
           AND prev.WorkDate BETWEEN DATEADD(DAY, -7, @WeekStart) AND DATEADD(DAY, -1, @WeekStart)
           AND NULLIF(LTRIM(RTRIM(prev.Comment)), '') IS NOT NULL
           -- one line per task per day
           AND NOT EXISTS
               (SELECT 1
                FROM dbo.TimesheetEntries AS existing
                WHERE existing.EmployeeId = hl.EmployeeId
                  AND existing.TaskId = prev.TaskId
                  AND existing.WorkDate = hl.WorkDate)
         -- same weekday last week first, then the biggest block of last week
         ORDER BY CASE WHEN prev.WorkDate = DATEADD(DAY, -7, hl.WorkDate) THEN 0 ELSE 1 END,
                  prev.Hours DESC,
                  prev.EntryId) AS lastweek;
END;
GO
