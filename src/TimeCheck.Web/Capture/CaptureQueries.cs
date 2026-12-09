using System.Data;
using System.Text.RegularExpressions;
using Dapper;
using TimeCheck.Web.Data;
using TimeCheck.Web.Shared;

namespace TimeCheck.Web.Capture;

/// <summary>Every database call the Capture screen makes.</summary>
public class CaptureQueries
{
    private readonly DbConnectionFactory _db;

    // A project number looks like 24-118: two digits, a dash, three digits.
    private static readonly Regex ProjectNumberPattern = new(@"\b\d{2}-\d{3}\b");

    public CaptureQueries(DbConnectionFactory db)
    {
        _db = db;
    }

    public async Task<List<PersonOption>> GetEmployeesAsync()
    {
        const string sql = """
            SELECT EmployeeId, CONCAT(FirstName, ' ', LastName) AS Name, Title
            FROM dbo.Employees
            ORDER BY LastName, FirstName;
            """;

        using var connection = _db.Create();
        return (await connection.QueryAsync<PersonOption>(sql)).ToList();
    }

    /// <summary>
    /// Monday of the newest week that has timesheet lines. After "Load sample
    /// week" this is the sample week. Null when the database is empty.
    /// </summary>
    public async Task<DateTime?> GetLatestWeekStartAsync()
    {
        const string sql = "SELECT dbo.fn_WeekStart(MAX(WorkDate)) FROM dbo.TimesheetEntries;";

        using var connection = _db.Create();
        return await connection.ExecuteScalarAsync<DateTime?>(sql);
    }

    public async Task<List<WeekEntry>> GetWeekEntriesAsync(int employeeId, DateTime weekStart)
    {
        // OUTER APPLY looks up the most recent Fixed flag on the line, or on
        // the employee's whole day, which is the reason a project manager
        // gave for sending it back.
        const string sql = """
            SELECT
                d.EntryId,
                d.ProjectId, d.ProjectNumber, d.ProjectName,
                d.PhaseId, d.PhaseCode, d.PhaseName,
                d.TaskId, d.TaskCode, d.TaskName,
                d.LaborCodeId, d.LaborCode,
                d.WorkDate, d.Hours, d.Comment, d.Source, d.SuggestedFrom, d.Status,
                sentback.Reason AS SentBackReason
            FROM dbo.vw_EntryDetails AS d
            OUTER APPLY
                (SELECT TOP (1) f.Reason
                 FROM dbo.Flags AS f
                 WHERE f.Status = 'Fixed'
                   AND (   f.EntryId = d.EntryId
                        OR (f.EntryId IS NULL AND f.EmployeeId = d.EmployeeId AND f.WorkDate = d.WorkDate))
                 ORDER BY f.FlagId DESC) AS sentback
            WHERE d.EmployeeId = @EmployeeId
              AND d.WorkDate BETWEEN @WeekStart AND @WeekEnd
            ORDER BY d.ProjectNumber, d.PhaseCode, d.TaskCode, d.LaborCode, d.WorkDate, d.EntryId;
            """;

        using var connection = _db.Create();
        var entries = await connection.QueryAsync<WeekEntry>(sql, new
        {
            EmployeeId = employeeId,
            WeekStart = weekStart,
            WeekEnd = weekStart.AddDays(6)
        });
        return entries.ToList();
    }

    public async Task<List<CalendarEventRow>> GetCalendarEventsAsync(int employeeId, DateTime weekStart)
    {
        const string sql = """
            SELECT ev.Subject, ev.StartsAt, ev.EndsAt, pr.ProjectNumber
            FROM dbo.CalendarEvents AS ev
            LEFT JOIN dbo.Projects AS pr ON pr.ProjectId = ev.ProjectId
            WHERE ev.EmployeeId = @EmployeeId
              AND ev.StartsAt >= @WeekStart
              AND ev.StartsAt <  @NextWeekStart
            ORDER BY ev.StartsAt;
            """;

        using var connection = _db.Create();
        var events = await connection.QueryAsync<CalendarEventRow>(sql, new
        {
            EmployeeId = employeeId,
            WeekStart = weekStart,
            NextWeekStart = weekStart.AddDays(7)
        });
        return events.ToList();
    }

    /// <summary>Pre-fills the week. See usp_SuggestWeek in /db/300_capture_suggest_week.sql.</summary>
    public async Task SuggestWeekAsync(DateTime weekStart, int employeeId)
    {
        using var connection = _db.Create();
        await connection.ExecuteAsync(
            "dbo.usp_SuggestWeek",
            new { WeekStart = weekStart, EmployeeId = employeeId },
            commandType: CommandType.StoredProcedure);
    }

    /// <summary>Confirm one row: its Draft lines for the week become Submitted. Returns how many lines changed.</summary>
    public async Task<int> ConfirmRowAsync(int employeeId, DateTime weekStart, TimesheetLineKey line)
    {
        const string sql = """
            UPDATE dbo.TimesheetEntries
            SET Status = 'Submitted'
            WHERE EmployeeId = @EmployeeId
              AND WorkDate BETWEEN @WeekStart AND @WeekEnd
              AND ProjectId = @ProjectId
              AND PhaseId = @PhaseId
              AND TaskId = @TaskId
              AND LaborCodeId = @LaborCodeId
              AND Status = 'Draft';
            """;

        using var connection = _db.Create();
        return await connection.ExecuteAsync(sql, new
        {
            EmployeeId = employeeId,
            WeekStart = weekStart,
            WeekEnd = weekStart.AddDays(6),
            line.ProjectId,
            line.PhaseId,
            line.TaskId,
            line.LaborCodeId
        });
    }

    /// <summary>Confirm every Draft line in the week. Returns how many lines changed.</summary>
    public async Task<int> ConfirmWeekAsync(int employeeId, DateTime weekStart)
    {
        const string sql = """
            UPDATE dbo.TimesheetEntries
            SET Status = 'Submitted'
            WHERE EmployeeId = @EmployeeId
              AND WorkDate BETWEEN @WeekStart AND @WeekEnd
              AND Status = 'Draft';
            """;

        using var connection = _db.Create();
        return await connection.ExecuteAsync(sql, new
        {
            EmployeeId = employeeId,
            WeekStart = weekStart,
            WeekEnd = weekStart.AddDays(6)
        });
    }

    /// <summary>
    /// Save an edited row. <paramref name="draftHours"/> has seven values,
    /// Monday first: the hours the employee wants in the editable (Draft) part
    /// of each day. Submitted and approved hours are never changed here.
    ///
    /// For each day: no hours typed removes the draft line, hours typed
    /// updates it, and hours typed on a day that had none adds a line.
    /// </summary>
    public async Task SaveRowAsync(int employeeId, DateTime weekStart, TimesheetLineKey line, decimal[] draftHours)
    {
        const string findDrafts = """
            SELECT EntryId
            FROM dbo.TimesheetEntries
            WHERE EmployeeId = @EmployeeId AND WorkDate = @WorkDate
              AND ProjectId = @ProjectId AND PhaseId = @PhaseId
              AND TaskId = @TaskId AND LaborCodeId = @LaborCodeId
              AND Status = 'Draft'
            ORDER BY EntryId;
            """;

        const string deleteEntries = "DELETE FROM dbo.TimesheetEntries WHERE EntryId IN @EntryIds;";

        // Hours changed by hand: the line is no longer a pure suggestion.
        const string updateHours = """
            UPDATE dbo.TimesheetEntries
            SET Hours = @Hours,
                Source = CASE WHEN Hours <> @Hours THEN 'Manual' ELSE Source END,
                SuggestedFrom = CASE WHEN Hours <> @Hours THEN NULL ELSE SuggestedFrom END
            WHERE EntryId = @EntryId;
            """;

        // A new day on an existing row. It borrows the comment from another
        // day of the same row this week, or failing that the task name, so
        // the line is never left without a description.
        const string insertEntry = """
            INSERT INTO dbo.TimesheetEntries
                (EmployeeId, ProjectId, PhaseId, TaskId, LaborCodeId, WorkDate, Hours, Comment, Source, Status)
            SELECT
                @EmployeeId, @ProjectId, @PhaseId, @TaskId, @LaborCodeId, @WorkDate, @Hours,
                ISNULL((SELECT TOP (1) e.Comment
                        FROM dbo.TimesheetEntries AS e
                        WHERE e.EmployeeId = @EmployeeId AND e.TaskId = @TaskId
                          AND e.WorkDate BETWEEN @WeekStart AND @WeekEnd
                          AND NULLIF(LTRIM(RTRIM(e.Comment)), '') IS NOT NULL
                        ORDER BY e.WorkDate),
                       (SELECT t.TaskName FROM dbo.Tasks AS t WHERE t.TaskId = @TaskId)),
                'Manual', 'Draft';
            """;

        using var connection = _db.Create();
        await connection.OpenAsync();

        // All seven days change together or not at all.
        using var transaction = connection.BeginTransaction();

        for (var day = 0; day < 7; day++)
        {
            var parameters = new
            {
                EmployeeId = employeeId,
                WorkDate = weekStart.AddDays(day),
                WeekStart = weekStart,
                WeekEnd = weekStart.AddDays(6),
                line.ProjectId,
                line.PhaseId,
                line.TaskId,
                line.LaborCodeId,
                Hours = draftHours[day]
            };

            var draftIds = (await connection.QueryAsync<int>(findDrafts, parameters, transaction)).ToList();

            if (draftIds.Count > 0 && draftHours[day] <= 0)
            {
                await connection.ExecuteAsync(deleteEntries, new { EntryIds = draftIds }, transaction);
            }
            else if (draftIds.Count > 0)
            {
                await connection.ExecuteAsync(updateHours, new { EntryId = draftIds[0], Hours = draftHours[day] }, transaction);

                // More than one draft in a cell is rare. Keep the first, drop the rest.
                if (draftIds.Count > 1)
                {
                    await connection.ExecuteAsync(deleteEntries, new { EntryIds = draftIds.Skip(1) }, transaction);
                }
            }
            else if (draftHours[day] > 0)
            {
                await connection.ExecuteAsync(insertEntry, parameters, transaction);
            }
        }

        transaction.Commit();
    }

    /// <summary>
    /// The tasks the "Add a row" picker offers: every task on an open phase
    /// of an open project the employee is assigned to, plus the Overhead
    /// projects (General Office, Time Off). With <paramref name="allProjects"/>
    /// every open client project is listed, assigned or not.
    /// </summary>
    public async Task<List<AddableTask>> GetAddableTasksAsync(int employeeId, bool allProjects)
    {
        const string sql = """
            SELECT
                t.TaskId,
                pr.ProjectNumber, pr.ProjectName,
                ph.PhaseCode, ph.PhaseName,
                t.TaskCode, t.TaskName,
                CASE WHEN pr.ChargeType = 'Overhead' THEN 1 ELSE 0 END AS IsOverhead,
                CASE WHEN pa.AssignmentId IS NULL THEN 0 ELSE 1 END    AS IsAssigned
            FROM dbo.Tasks AS t
            JOIN dbo.Phases   AS ph ON ph.PhaseId   = t.PhaseId
            JOIN dbo.Projects AS pr ON pr.ProjectId = ph.ProjectId
            LEFT JOIN dbo.ProjectAssignments AS pa
                ON pa.ProjectId = pr.ProjectId AND pa.EmployeeId = @EmployeeId
            WHERE pr.Status = 'Open'
              AND ph.Status = 'Open'
              AND (pr.ChargeType = 'Overhead' OR pa.AssignmentId IS NOT NULL OR @AllProjects = 1)
            -- the employee's own projects first, then the rest, then Overhead
            ORDER BY CASE WHEN pr.ChargeType = 'Overhead' THEN 2
                          WHEN pa.AssignmentId IS NULL    THEN 1
                          ELSE 0 END,
                     pr.ProjectNumber, ph.PhaseCode, t.TaskCode;
            """;

        using var connection = _db.Create();
        var tasks = await connection.QueryAsync<AddableTask>(sql, new { EmployeeId = employeeId, AllProjects = allProjects });
        return tasks.ToList();
    }

    /// <summary>
    /// Works out the timesheet row a task belongs to for this employee: its
    /// phase and project, and the labor code to charge under (the one on the
    /// employee's assignment, or their usual one when they are not assigned).
    /// Null when the task does not exist or its phase or project is closed.
    /// </summary>
    public async Task<TimesheetLineKey?> FindOpenTaskAsync(int employeeId, int taskId)
    {
        const string sql = """
            SELECT pr.ProjectId, ph.PhaseId, t.TaskId,
                   ISNULL(pa.LaborCodeId, emp.DefaultLaborCodeId) AS LaborCodeId
            FROM dbo.Tasks AS t
            JOIN dbo.Phases    AS ph  ON ph.PhaseId   = t.PhaseId
            JOIN dbo.Projects  AS pr  ON pr.ProjectId = ph.ProjectId
            JOIN dbo.Employees AS emp ON emp.EmployeeId = @EmployeeId
            LEFT JOIN dbo.ProjectAssignments AS pa
                ON pa.ProjectId = pr.ProjectId AND pa.EmployeeId = emp.EmployeeId
            WHERE t.TaskId = @TaskId
              AND pr.Status = 'Open'
              AND ph.Status = 'Open';
            """;

        using var connection = _db.Create();
        return await connection.QuerySingleOrDefaultAsync<TimesheetLineKey>(sql, new { EmployeeId = employeeId, TaskId = taskId });
    }

    /// <summary>The days of the week on which the employee already has a line on this task, in any status.</summary>
    public async Task<List<DateTime>> GetDaysAlreadyOnTaskAsync(int employeeId, DateTime weekStart, int taskId)
    {
        const string sql = """
            SELECT DISTINCT WorkDate
            FROM dbo.TimesheetEntries
            WHERE EmployeeId = @EmployeeId
              AND TaskId = @TaskId
              AND WorkDate BETWEEN @WeekStart AND @WeekEnd
            ORDER BY WorkDate;
            """;

        using var connection = _db.Create();
        var days = await connection.QueryAsync<DateTime>(sql, new
        {
            EmployeeId = employeeId,
            TaskId = taskId,
            WeekStart = weekStart,
            WeekEnd = weekStart.AddDays(6)
        });
        return days.ToList();
    }

    /// <summary>
    /// Adds a row the employee typed in themselves: one Draft line for each
    /// day that has hours. <paramref name="hours"/> has seven values, Monday
    /// first. The lines are 'Manual', so "Refresh suggestions" leaves them
    /// alone, and Draft, so nothing is audited until the row is confirmed.
    /// Returns how many lines were added.
    /// </summary>
    public async Task<int> AddRowAsync(int employeeId, DateTime weekStart, TimesheetLineKey line, decimal[] hours, string? comment)
    {
        // EnteredAt is not listed, so the database fills in the time now.
        const string sql = """
            INSERT INTO dbo.TimesheetEntries
                (EmployeeId, ProjectId, PhaseId, TaskId, LaborCodeId, WorkDate, Hours, Comment, Source, Status)
            VALUES
                (@EmployeeId, @ProjectId, @PhaseId, @TaskId, @LaborCodeId, @WorkDate, @Hours, @Comment, 'Manual', 'Draft');
            """;

        using var connection = _db.Create();
        await connection.OpenAsync();

        // The whole row is added or none of it.
        using var transaction = connection.BeginTransaction();
        var linesAdded = 0;

        for (var day = 0; day < 7; day++)
        {
            if (hours[day] <= 0)
            {
                continue;
            }

            linesAdded += await connection.ExecuteAsync(sql, new
            {
                EmployeeId = employeeId,
                line.ProjectId,
                line.PhaseId,
                line.TaskId,
                line.LaborCodeId,
                WorkDate = weekStart.AddDays(day),
                Hours = hours[day],
                Comment = comment
            }, transaction);
        }

        transaction.Commit();
        return linesAdded;
    }

    /// <summary>
    /// Adds events from an uploaded calendar file to one employee's calendar.
    /// An event is tied to a project when its subject contains a project
    /// number that exists. Returns how many events were added and how many of
    /// those matched a project.
    /// </summary>
    public async Task<(int Added, int Matched)> AddCalendarEventsAsync(int employeeId, List<IcsEvent> events)
    {
        // The WHERE NOT EXISTS skips an event that is already there, so
        // uploading the same file twice does not double the hours.
        const string sql = """
            INSERT INTO dbo.CalendarEvents (EmployeeId, Subject, StartsAt, EndsAt, ProjectId)
            OUTPUT inserted.ProjectId
            SELECT @EmployeeId, @Subject, @StartsAt, @EndsAt,
                   (SELECT pr.ProjectId FROM dbo.Projects AS pr WHERE pr.ProjectNumber = @ProjectNumber)
            WHERE NOT EXISTS
                  (SELECT 1
                   FROM dbo.CalendarEvents AS ev
                   WHERE ev.EmployeeId = @EmployeeId
                     AND ev.Subject = @Subject
                     AND ev.StartsAt = @StartsAt
                     AND ev.EndsAt = @EndsAt);
            """;

        var added = 0;
        var matched = 0;

        using var connection = _db.Create();

        foreach (var calendarEvent in events)
        {
            var subject = calendarEvent.Summary.Length > 200
                ? calendarEvent.Summary.Substring(0, 200)
                : calendarEvent.Summary;

            var projectNumberMatch = ProjectNumberPattern.Match(subject);

            // One row comes back per event inserted, holding the matched ProjectId (or null).
            var insertedProjectIds = await connection.QueryAsync<int?>(sql, new
            {
                EmployeeId = employeeId,
                Subject = subject,
                StartsAt = calendarEvent.Start,
                EndsAt = calendarEvent.End,
                ProjectNumber = projectNumberMatch.Success ? projectNumberMatch.Value : null
            });

            foreach (var projectId in insertedProjectIds)
            {
                added++;
                if (projectId != null)
                {
                    matched++;
                }
            }
        }

        return (added, matched);
    }

    /// <summary>Two open projects the employee is assigned to, for the sample calendar file.</summary>
    public async Task<List<string>> GetSampleProjectNumbersAsync(int employeeId)
    {
        const string sql = """
            SELECT TOP (2) pr.ProjectNumber
            FROM dbo.ProjectAssignments AS pa
            JOIN dbo.Projects AS pr ON pr.ProjectId = pa.ProjectId
            WHERE pa.EmployeeId = @EmployeeId
              AND pr.Status = 'Open'
            ORDER BY pr.ProjectNumber DESC;
            """;

        using var connection = _db.Create();
        return (await connection.QueryAsync<string>(sql, new { EmployeeId = employeeId })).ToList();
    }
}
