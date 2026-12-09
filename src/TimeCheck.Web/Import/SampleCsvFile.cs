using System.Text;
using Dapper;
using TimeCheck.Web.Data;
using TimeCheck.Web.Shared;

namespace TimeCheck.Web.Import;

/// <summary>
/// Writes a small CSV that matches whatever sample data is loaded right now,
/// so there is always a file to try the Import screen with.
///
/// The file is built to show both kinds of checking:
///   - five ordinary lines that import cleanly,
///   - one line repeated            (imports, then the Duplicate rule flags it),
///   - one line on a closed phase   (imports, then the ClosedPhase rule flags it),
///   - one unknown project and one impossible number of hours (rejected at the door).
///
/// Every line is dated the Saturday before the sample week. The sample data
/// has no weekend hours, so the imported lines are easy to find afterwards
/// and cannot collide with a line that is already there.
/// </summary>
public class SampleCsvFile
{
    private readonly DbConnectionFactory _db;

    public SampleCsvFile(DbConnectionFactory db)
    {
        _db = db;
    }

    public async Task<string> BuildAsync()
    {
        // Ordinary lines: one per employee, on a project they are assigned to,
        // on an open phase with plenty of budget left (so no rule has a reason
        // to flag them).
        const string ordinaryLinesSql = """
            SELECT TOP (5) picked.EmployeeNumber, picked.ProjectNumber, picked.PhaseCode, picked.TaskCode, picked.LaborCode
            FROM
                (SELECT emp.EmployeeNumber, pr.ProjectNumber, ph.PhaseCode, t.TaskCode, lc.Code AS LaborCode,
                        ROW_NUMBER() OVER (PARTITION BY a.EmployeeId ORDER BY pr.ProjectNumber) AS ChoiceNumber
                 FROM dbo.ProjectAssignments AS a
                 JOIN dbo.Employees  AS emp ON emp.EmployeeId = a.EmployeeId
                 JOIN dbo.LaborCodes AS lc  ON lc.LaborCodeId = a.LaborCodeId
                 JOIN dbo.Projects   AS pr  ON pr.ProjectId   = a.ProjectId
                 JOIN dbo.Phases     AS ph  ON ph.ProjectId   = pr.ProjectId
                 JOIN dbo.Tasks      AS t   ON t.PhaseId      = ph.PhaseId AND t.TaskCode = '010'
                 WHERE pr.ChargeType = 'Regular'
                   AND pr.Status = 'Open'
                   AND ph.Status = 'Open'
                   AND ph.BudgetedHours - 40 >=
                       (SELECT ISNULL(SUM(e.Hours), 0) FROM dbo.TimesheetEntries AS e WHERE e.PhaseId = ph.PhaseId)) AS picked
            WHERE picked.ChoiceNumber = 1
            ORDER BY picked.EmployeeNumber DESC;
            """;

        // The closed-phase line: the most recently closed phase on a project
        // that is still open, charged by someone assigned to that project.
        const string closedPhaseLineSql = """
            SELECT TOP (1) emp.EmployeeNumber, pr.ProjectNumber, ph.PhaseCode, t.TaskCode, lc.Code AS LaborCode
            FROM dbo.ProjectAssignments AS a
            JOIN dbo.Employees  AS emp ON emp.EmployeeId = a.EmployeeId
            JOIN dbo.LaborCodes AS lc  ON lc.LaborCodeId = a.LaborCodeId
            JOIN dbo.Projects   AS pr  ON pr.ProjectId   = a.ProjectId
            JOIN dbo.Phases     AS ph  ON ph.ProjectId   = pr.ProjectId
            JOIN dbo.Tasks      AS t   ON t.PhaseId      = ph.PhaseId AND t.TaskCode = '010'
            WHERE pr.ChargeType = 'Regular'
              AND pr.Status = 'Open'
              AND ph.Status = 'Closed'
              AND ph.ClosedDate < @WorkDate
              AND ph.BudgetedHours - 10 >=
                  (SELECT ISNULL(SUM(e.Hours), 0) FROM dbo.TimesheetEntries AS e WHERE e.PhaseId = ph.PhaseId)
            ORDER BY ph.ClosedDate DESC, emp.EmployeeNumber;
            """;

        using var connection = _db.Create();

        var saturday = await connection.QuerySingleAsync<DateTime>(
            "SELECT CAST(DATEADD(DAY, -2, dbo.fn_SampleWeekStart()) AS DATETIME2);");
        var ordinaryLines = (await connection.QueryAsync<SampleLine>(ordinaryLinesSql)).ToList();
        var closedPhaseLine = await connection.QuerySingleOrDefaultAsync<SampleLine>(closedPhaseLineSql, new { WorkDate = saturday });

        var workDate = Display.IsoDate(saturday);
        var enteredAt = workDate + " 16:30";   // entered the same day, so the line is not late

        var hours = new[] { "3.5", "2", "4", "2.5", "3" };
        var comments = new[]
        {
            "Weekend work to meet the submission deadline",
            "Site review, then markup of drawings",          // has a comma, so it is written in quotes
            "Responded to contractor questions",
            "Updated calculations after client comments",
            "Prepared figures for Monday's meeting"
        };

        var csv = new StringBuilder();
        csv.AppendLine("EmployeeNumber,ProjectNumber,PhaseCode,TaskCode,LaborCode,WorkDate,Hours,Comment,EnteredAt");

        for (var i = 0; i < ordinaryLines.Count; i++)
        {
            var line = ordinaryLines[i];
            csv.AppendLine(CsvText.Line(line.EmployeeNumber, line.ProjectNumber, line.PhaseCode, line.TaskCode,
                                        line.LaborCode, workDate, hours[i], comments[i], enteredAt));
        }

        if (ordinaryLines.Count > 0)
        {
            // The first line again, exactly: the Duplicate rule should catch it.
            var first = ordinaryLines[0];
            csv.AppendLine(CsvText.Line(first.EmployeeNumber, first.ProjectNumber, first.PhaseCode, first.TaskCode,
                                        first.LaborCode, workDate, hours[0], comments[0], enteredAt));

            // Two rows that cannot be stored at all.
            csv.AppendLine(CsvText.Line(first.EmployeeNumber, "99-999", "01", "010",
                                        first.LaborCode, workDate, "2", "Project number that does not exist", enteredAt));
            csv.AppendLine(CsvText.Line(first.EmployeeNumber, first.ProjectNumber, first.PhaseCode, first.TaskCode,
                                        first.LaborCode, workDate, "30", "More hours than there are in a day", enteredAt));
        }

        if (closedPhaseLine != null)
        {
            csv.AppendLine(CsvText.Line(closedPhaseLine.EmployeeNumber, closedPhaseLine.ProjectNumber, closedPhaseLine.PhaseCode,
                                        closedPhaseLine.TaskCode, closedPhaseLine.LaborCode, workDate, "1.5",
                                        "Follow-up on record drawings", enteredAt));
        }

        return csv.ToString();
    }

    /// <summary>The codes that identify one line, as they are written in the file.</summary>
    private class SampleLine
    {
        public string EmployeeNumber { get; set; } = "";
        public string ProjectNumber { get; set; } = "";
        public string PhaseCode { get; set; } = "";
        public string TaskCode { get; set; } = "";
        public string LaborCode { get; set; } = "";
    }
}
