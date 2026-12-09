using System.Globalization;
using Dapper;
using TimeCheck.Web.Check;
using TimeCheck.Web.Data;

namespace TimeCheck.Web.Import;

/// <summary>
/// Takes rows from any ITimesheetSource, checks them, saves the good ones as
/// submitted timesheet lines and runs the audit over them.
///
/// Two kinds of checking happen to an imported row, and they are different:
///   1. Can it be stored at all? (Does the project exist? Is the date a date?)
///      If not, the row is rejected here and listed with the reason.
///   2. Is it suspicious? (A duplicate, a closed phase...) Those rows ARE
///      imported, and the audit rules flag them on the Check screen, exactly
///      as they would for hours typed in by hand.
/// </summary>
public class TimesheetImporter
{
    /// <summary>A prototype limit, so one upload cannot fill the database.</summary>
    public const int MaxRows = 2000;

    private static readonly string[] EnteredAtFormats =
    {
        "yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd"
    };

    private readonly DbConnectionFactory _db;
    private readonly CheckQueries _audit;

    public TimesheetImporter(DbConnectionFactory db, CheckQueries audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<ImportResult> ImportAsync(ITimesheetSource source)
    {
        var rows = await source.ReadRowsAsync();
        if (rows.Count > MaxRows)
        {
            throw new FormatException($"The file has {rows.Count:N0} rows. This prototype imports at most {MaxRows:N0} at a time.");
        }

        var result = new ImportResult { SourceDescription = source.Description, RowsRead = rows.Count };
        var newEntryIds = new List<int>();

        using (var connection = _db.Create())
        {
            await connection.OpenAsync();
            var lookups = await ImportLookups.LoadAsync(connection);

            // Step 1: sort the rows into lines that can be stored and rows that cannot.
            var entries = new List<NewEntry>();
            foreach (var row in rows)
            {
                var entry = new NewEntry();
                var problem = FillEntry(entry, row, lookups);

                if (problem == null)
                {
                    entries.Add(entry);
                }
                else
                {
                    result.Rejected.Add(new RejectedRow
                    {
                        RowNumber = row.RowNumber,
                        Summary = $"{row.EmployeeNumber} · {row.ProjectNumber} · {row.WorkDate} · {row.Hours} h",
                        Reason = problem
                    });
                }
            }

            // Step 2: save the good lines. One transaction, so a failure
            // part-way through leaves nothing half-imported.
            const string insertSql = """
                INSERT INTO dbo.TimesheetEntries
                    (EmployeeId, ProjectId, PhaseId, TaskId, LaborCodeId, WorkDate, Hours, Comment, EnteredAt, Source, Status)
                VALUES
                    (@EmployeeId, @ProjectId, @PhaseId, @TaskId, @LaborCodeId, @WorkDate, @Hours, @Comment, @EnteredAt, 'Imported', 'Submitted');

                SELECT CAST(SCOPE_IDENTITY() AS INT);
                """;

            using var transaction = connection.BeginTransaction();
            foreach (var entry in entries)
            {
                newEntryIds.Add(await connection.QuerySingleAsync<int>(insertSql, entry, transaction));
            }
            transaction.Commit();

            result.RowsImported = entries.Count;
            result.HoursImported = entries.Sum(entry => entry.Hours);
        }

        // Step 3: audit, then count the flags that landed on the new lines.
        if (newEntryIds.Count > 0)
        {
            await _audit.RunAuditAsync();

            using var connection = _db.Create();
            result.FlagsRaised = await connection.QuerySingleAsync<int>(
                "SELECT COUNT(*) FROM dbo.Flags WHERE Status = 'Open' AND EntryId IN @EntryIds;",
                new { EntryIds = newEntryIds });
        }

        return result;
    }

    /// <summary>
    /// Translates one row of text into a line ready to save. Returns null
    /// when the row is good, or the reason it cannot be imported.
    /// </summary>
    private static string? FillEntry(NewEntry entry, ImportedRow row, ImportLookups lookups)
    {
        var employeeId = lookups.EmployeeId(row.EmployeeNumber);
        if (employeeId == null)
        {
            return $"Employee number '{row.EmployeeNumber}' is not on file.";
        }

        var projectId = lookups.ProjectId(row.ProjectNumber);
        if (projectId == null)
        {
            return $"Project '{row.ProjectNumber}' is not on file.";
        }

        var phaseId = lookups.PhaseId(projectId.Value, row.PhaseCode);
        if (phaseId == null)
        {
            return $"Project {row.ProjectNumber} has no phase '{row.PhaseCode}'.";
        }

        var taskId = lookups.TaskId(phaseId.Value, row.TaskCode);
        if (taskId == null)
        {
            return $"Phase {row.PhaseCode} of project {row.ProjectNumber} has no task '{row.TaskCode}'.";
        }

        var laborCodeId = lookups.LaborCodeId(row.LaborCode);
        if (laborCodeId == null)
        {
            return $"Labor code '{row.LaborCode}' is not on file.";
        }

        if (!DateTime.TryParseExact(row.WorkDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var workDate))
        {
            return $"Work date '{row.WorkDate}' is not a date in the form 2026-12-05.";
        }

        if (!decimal.TryParse(row.Hours, NumberStyles.Number, CultureInfo.InvariantCulture, out var hours))
        {
            return $"Hours '{row.Hours}' is not a number.";
        }

        if (hours <= 0 || hours > 24)
        {
            return $"Hours must be more than 0 and no more than 24 (found {row.Hours}).";
        }

        if (row.Comment.Length > 400)
        {
            return "The comment is longer than 400 characters.";
        }

        // EnteredAt is optional. Without it the line counts as entered now.
        var enteredAt = DateTime.Now;
        if (row.EnteredAt != ""
            && !DateTime.TryParseExact(row.EnteredAt, EnteredAtFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out enteredAt))
        {
            return $"Entered-at '{row.EnteredAt}' is not in the form 2026-12-05 16:30.";
        }

        entry.EmployeeId = employeeId.Value;
        entry.ProjectId = projectId.Value;
        entry.PhaseId = phaseId.Value;
        entry.TaskId = taskId.Value;
        entry.LaborCodeId = laborCodeId.Value;
        entry.WorkDate = workDate;
        entry.Hours = Math.Round(hours, 2);
        entry.Comment = row.Comment == "" ? null : row.Comment;   // a blank comment is imported as blank; that is an audit question, not a file problem
        entry.EnteredAt = enteredAt;

        return null;
    }

    /// <summary>A checked line, with every name already turned into its ID. The properties match the INSERT's parameters.</summary>
    private class NewEntry
    {
        public int EmployeeId { get; set; }
        public int ProjectId { get; set; }
        public int PhaseId { get; set; }
        public int TaskId { get; set; }
        public int LaborCodeId { get; set; }
        public DateTime WorkDate { get; set; }
        public decimal Hours { get; set; }
        public string? Comment { get; set; }
        public DateTime EnteredAt { get; set; }
    }
}
