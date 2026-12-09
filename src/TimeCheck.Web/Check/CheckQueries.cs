using System.Data;
using Dapper;
using TimeCheck.Web.Data;
using TimeCheck.Web.Shared;

namespace TimeCheck.Web.Check;

/// <summary>
/// Every database call the Check screen makes. The page model decides what
/// to show; this class only knows how to ask the database for it.
/// </summary>
public class CheckQueries
{
    private readonly DbConnectionFactory _db;

    public CheckQueries(DbConnectionFactory db)
    {
        _db = db;
    }

    /// <summary>The people in the project manager picker: anyone who manages a client project.</summary>
    public async Task<List<PersonOption>> GetProjectManagersAsync()
    {
        const string sql = """
            SELECT e.EmployeeId, CONCAT(e.FirstName, ' ', e.LastName) AS Name, e.Title
            FROM dbo.Employees AS e
            WHERE EXISTS (SELECT 1
                          FROM dbo.Projects AS pr
                          WHERE pr.ProjectManagerId = e.EmployeeId
                            AND pr.ChargeType = 'Regular')
            ORDER BY e.LastName, e.FirstName;
            """;

        using var connection = _db.Create();
        return (await connection.QueryAsync<PersonOption>(sql)).ToList();
    }

    /// <summary>
    /// Open flags, biggest dollar amount first within each project manager.
    /// Both filters are optional: null means "all".
    /// </summary>
    public async Task<List<FlagRow>> GetOpenFlagsAsync(int? projectManagerId, string? ruleCode)
    {
        // LEFT JOINs because a whole-day flag has no timesheet line, and so
        // no project and no project manager. Those sort to the end.
        const string sql = """
            SELECT
                f.FlagId, f.RuleCode, f.Severity, f.Reason, f.DollarsAtRisk,
                f.EntryId,
                ISNULL(d.EmployeeId, f.EmployeeId)                            AS EmployeeId,
                ISNULL(d.EmployeeName, CONCAT(emp.FirstName, ' ', emp.LastName)) AS EmployeeName,
                ISNULL(d.WorkDate, f.WorkDate)                                AS WorkDate,
                d.ProjectNumber, d.ProjectName, d.PhaseCode, d.TaskName, d.Hours,
                d.ProjectManagerId,
                CONCAT(pm.FirstName, ' ', pm.LastName)                        AS ProjectManagerName
            FROM dbo.Flags AS f
            LEFT JOIN dbo.vw_EntryDetails AS d ON d.EntryId = f.EntryId
            LEFT JOIN dbo.Employees AS emp ON emp.EmployeeId = f.EmployeeId
            LEFT JOIN dbo.Employees AS pm  ON pm.EmployeeId = d.ProjectManagerId
            WHERE f.Status = 'Open'
              AND (@ProjectManagerId IS NULL OR d.ProjectManagerId = @ProjectManagerId)
              AND (@RuleCode IS NULL OR f.RuleCode = @RuleCode)
            ORDER BY CASE WHEN d.ProjectManagerId IS NULL THEN 1 ELSE 0 END,
                     pm.LastName, pm.FirstName,
                     f.DollarsAtRisk DESC, f.FlagId;
            """;

        using var connection = _db.Create();
        var flags = await connection.QueryAsync<FlagRow>(sql, new { ProjectManagerId = projectManagerId, RuleCode = ruleCode });
        return flags.ToList();
    }

    public async Task<FlagRow?> GetFlagAsync(int flagId)
    {
        const string sql = """
            SELECT
                f.FlagId, f.RuleCode, f.Severity, f.Reason, f.DollarsAtRisk,
                f.EntryId,
                ISNULL(d.EmployeeId, f.EmployeeId)                            AS EmployeeId,
                ISNULL(d.EmployeeName, CONCAT(emp.FirstName, ' ', emp.LastName)) AS EmployeeName,
                ISNULL(d.WorkDate, f.WorkDate)                                AS WorkDate,
                d.ProjectNumber, d.ProjectName, d.PhaseCode, d.TaskName, d.Hours
            FROM dbo.Flags AS f
            LEFT JOIN dbo.vw_EntryDetails AS d ON d.EntryId = f.EntryId
            LEFT JOIN dbo.Employees AS emp ON emp.EmployeeId = f.EmployeeId
            WHERE f.FlagId = @FlagId;
            """;

        using var connection = _db.Create();
        return await connection.QuerySingleOrDefaultAsync<FlagRow>(sql, new { FlagId = flagId });
    }

    /// <summary>The tile figures, for the same filters as the flag list.</summary>
    public async Task<CheckSummary> GetSummaryAsync(int? projectManagerId, string? ruleCode)
    {
        // One timesheet line can be flagged by two rules (a duplicate that is
        // also over budget). Its dollars must only be counted once, so the
        // flags are first rolled up to "one row per thing flagged", keeping
        // the larger amount.
        //
        // Known limit: a whole-day flag (ImpossibleDay) and a flag on one of
        // that day's lines are two different "things", so those dollars
        // would be counted in both. The sample data has no such overlap.
        const string sql = """
            WITH OpenFlags AS
            (
                SELECT f.FlagId, f.EntryId, f.EmployeeId, f.WorkDate, f.DollarsAtRisk, d.ProjectId
                FROM dbo.Flags AS f
                LEFT JOIN dbo.vw_EntryDetails AS d ON d.EntryId = f.EntryId
                WHERE f.Status = 'Open'
                  AND (@ProjectManagerId IS NULL OR d.ProjectManagerId = @ProjectManagerId)
                  AND (@RuleCode IS NULL OR f.RuleCode = @RuleCode)
            ),
            ThingsFlagged AS
            (
                SELECT MAX(DollarsAtRisk) AS DollarsAtRisk
                FROM OpenFlags
                GROUP BY EntryId, EmployeeId, WorkDate
            )
            SELECT
                (SELECT ISNULL(SUM(DollarsAtRisk), 0) FROM ThingsFlagged)  AS BillingAtRisk,
                (SELECT COUNT(DISTINCT EntryId) FROM OpenFlags)            AS EntriesFlagged,
                (SELECT COUNT(DISTINCT ProjectId) FROM OpenFlags)          AS ProjectsAffected,
                (SELECT COUNT(*) FROM OpenFlags)                           AS OpenFlags,
                (SELECT COUNT(*) FROM dbo.Flags WHERE Status = 'Fixed')     AS FixedFlags,
                (SELECT COUNT(*) FROM dbo.Flags WHERE Status = 'Dismissed') AS DismissedFlags,
                (SELECT ISNULL(SUM(e.Hours), 0)
                 FROM dbo.TimesheetEntries AS e
                 JOIN dbo.Projects AS pr ON pr.ProjectId = e.ProjectId
                 WHERE e.Status = 'Submitted'
                   AND (@ProjectManagerId IS NULL OR pr.ProjectManagerId = @ProjectManagerId)) AS HoursAwaitingApproval;
            """;

        using var connection = _db.Create();
        return await connection.QuerySingleAsync<CheckSummary>(sql, new { ProjectManagerId = projectManagerId, RuleCode = ruleCode });
    }

    /// <summary>Open flags counted per rule, for the bar chart and the rule filter.</summary>
    public async Task<List<RuleCount>> GetOpenFlagsByRuleAsync(int? projectManagerId)
    {
        const string sql = """
            SELECT f.RuleCode, COUNT(*) AS OpenFlags
            FROM dbo.Flags AS f
            LEFT JOIN dbo.vw_EntryDetails AS d ON d.EntryId = f.EntryId
            WHERE f.Status = 'Open'
              AND (@ProjectManagerId IS NULL OR d.ProjectManagerId = @ProjectManagerId)
            GROUP BY f.RuleCode
            ORDER BY COUNT(*) DESC, f.RuleCode;
            """;

        using var connection = _db.Create();
        return (await connection.QueryAsync<RuleCount>(sql, new { ProjectManagerId = projectManagerId })).ToList();
    }

    public async Task<List<ScorecardRow>> GetScorecardAsync()
    {
        const string sql = """
            SELECT RuleCode, Seeded, Caught, Missed, FalsePositives
            FROM dbo.vw_Scorecard
            ORDER BY RuleCode;
            """;

        using var connection = _db.Create();
        return (await connection.QueryAsync<ScorecardRow>(sql)).ToList();
    }

    /// <summary>Fix: send the hours back to the employee. See usp_FixFlag in /db/310_check_actions.sql.</summary>
    public async Task FixAsync(int flagId)
    {
        using var connection = _db.Create();
        await connection.ExecuteAsync("dbo.usp_FixFlag", new { FlagId = flagId }, commandType: CommandType.StoredProcedure);
    }

    /// <summary>Dismiss: the project manager has looked and the hours are fine as they are.</summary>
    public async Task DismissAsync(int flagId)
    {
        const string sql = """
            UPDATE dbo.Flags
            SET Status = 'Dismissed'
            WHERE FlagId = @FlagId
              AND Status = 'Open';
            """;

        using var connection = _db.Create();
        await connection.ExecuteAsync(sql, new { FlagId = flagId });
    }

    /// <summary>Runs every audit rule again. See usp_RunAllRules in /db/210_run_all_rules.sql.</summary>
    public async Task RunAuditAsync()
    {
        using var connection = _db.Create();
        await connection.ExecuteAsync("dbo.usp_RunAllRules", commandType: CommandType.StoredProcedure);
    }

    /// <summary>Approves every submitted line with no open flag and returns how many lines that was.</summary>
    public async Task<int> ApproveUnflaggedHoursAsync(int? projectManagerId)
    {
        using var connection = _db.Create();
        return await connection.ExecuteScalarAsync<int>(
            "dbo.usp_ApproveUnflaggedHours",
            new { ProjectManagerId = projectManagerId },
            commandType: CommandType.StoredProcedure);
    }
}
