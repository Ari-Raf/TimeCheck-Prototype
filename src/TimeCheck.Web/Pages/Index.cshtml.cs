using Dapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;
using TimeCheck.Web.Data;
using TimeCheck.Web.Home;

namespace TimeCheck.Web.Pages;

public class IndexModel : PageModel
{
    private readonly DbConnectionFactory _db;
    private readonly DbScriptRunner _scriptRunner;

    public IndexModel(DbConnectionFactory db, DbScriptRunner scriptRunner)
    {
        _db = db;
        _scriptRunner = scriptRunner;
    }

    /// <summary>Null until sample data has been loaded.</summary>
    public HomeSummary? Summary { get; private set; }

    /// <summary>Set when the database server cannot be reached at all.</summary>
    public string? DatabaseProblem { get; private set; }

    [TempData]
    public string? Message { get; set; }

    public async Task OnGetAsync()
    {
        // One round trip for every figure on the page.
        const string sql = """
            SELECT
                (SELECT COUNT(*) FROM dbo.Employees)                                AS Employees,
                (SELECT COUNT(*) FROM dbo.Projects WHERE ChargeType = 'Regular')    AS ClientProjects,
                (SELECT COUNT(*) FROM dbo.TimesheetEntries)                         AS TimesheetLines,
                (SELECT COUNT(*) FROM dbo.CalendarEvents)                           AS CalendarEvents,
                (SELECT COUNT(*) FROM dbo.SeededErrors)                             AS PlantedMistakes,
                (SELECT dbo.fn_WeekStart(MAX(WorkDate)) FROM dbo.TimesheetEntries)  AS SampleWeekStart,

                (SELECT COUNT(DISTINCT EmployeeId) FROM dbo.TimesheetEntries WHERE Status = 'Draft') AS TimesheetsWithSuggestions,
                (SELECT ISNULL(SUM(Hours), 0) FROM dbo.TimesheetEntries WHERE Status = 'Draft')      AS SuggestedHours,

                (SELECT COUNT(*) FROM dbo.Flags WHERE Status = 'Open')              AS OpenFlags,
                -- a line flagged by two rules is counted once, at the larger amount
                (SELECT ISNULL(SUM(x.DollarsAtRisk), 0)
                 FROM (SELECT MAX(DollarsAtRisk) AS DollarsAtRisk
                       FROM dbo.Flags
                       WHERE Status = 'Open'
                       GROUP BY EntryId, EmployeeId, WorkDate) AS x)                AS BillingAtRisk,

                (SELECT ISNULL(SUM(Hours), 0) FROM dbo.vw_ExportableEntries)          AS HoursReadyToExport,
                (SELECT ISNULL(SUM(BillableAmount), 0) FROM dbo.vw_ExportableEntries) AS AmountReadyToInvoice;
            """;

        try
        {
            using var connection = _db.Create();
            var summary = await connection.QuerySingleAsync<HomeSummary>(sql);

            // An empty Employees table means the tables exist but nothing is loaded.
            Summary = summary.Employees > 0 ? summary : null;
        }
        // Error 208 is "Invalid object name" and 4060 is "Cannot open database":
        // the server is there but the database has not been built yet. That is
        // not a problem, it just means "Load sample week" has not been clicked.
        catch (SqlException ex) when (ex.Number is 208 or 4060)
        {
            Summary = null;
        }
        // Anything else: the server is off, or (PlatformNotSupportedException)
        // the default LocalDB connection string is being used on a Mac.
        catch (Exception ex) when (ex is SqlException or PlatformNotSupportedException)
        {
            DatabaseProblem = ex.Message;
        }
    }

    /// <summary>
    /// "Load sample week": rebuilds the database from the /db scripts, which
    /// reloads the sample data, pre-fills the sample week and runs the audit.
    /// </summary>
    public async Task<IActionResult> OnPostLoadSampleAsync()
    {
        try
        {
            var scriptsRun = await _scriptRunner.RunAllAsync();
            Message = $"Sample week loaded ({scriptsRun.Count} database scripts run). "
                    + "Timesheets are pre-filled and the audit has been run.";
        }
        catch (Exception ex) when (ex is SqlException or PlatformNotSupportedException or InvalidOperationException)
        {
            Message = "The sample week could not be loaded: " + ex.Message;
        }

        return RedirectToPage();
    }
}
