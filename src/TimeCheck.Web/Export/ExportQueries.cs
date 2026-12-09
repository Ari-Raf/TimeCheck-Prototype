using Dapper;
using TimeCheck.Web.Data;

namespace TimeCheck.Web.Export;

/// <summary>
/// Every database call the Export screen makes. Payroll and invoices both
/// read from vw_ExportableEntries, which is the single definition of "hours
/// that may leave the building": approved, with no open flag.
/// </summary>
public class ExportQueries
{
    private readonly DbConnectionFactory _db;

    public ExportQueries(DbConnectionFactory db)
    {
        _db = db;
    }

    /// <summary>The first and last work date that has anything to export. Used as the default period.</summary>
    public async Task<(DateTime? First, DateTime? Last)> GetExportablePeriodAsync()
    {
        const string sql = "SELECT MIN(WorkDate) AS First, MAX(WorkDate) AS Last FROM dbo.vw_ExportableEntries;";

        using var connection = _db.Create();
        return await connection.QuerySingleAsync<(DateTime?, DateTime?)>(sql);
    }

    public async Task<List<PayrollRow>> GetPayrollAsync(DateTime from, DateTime to)
    {
        const string sql = """
            SELECT
                x.EmployeeNumber,
                x.EmployeeName,
                SUM(CASE WHEN x.ChargeType = 'Regular'  THEN x.Hours ELSE 0 END) AS ProjectHours,
                SUM(CASE WHEN x.ChargeType = 'Overhead' THEN x.Hours ELSE 0 END) AS OverheadHours,
                SUM(x.Hours) AS TotalHours
            FROM dbo.vw_ExportableEntries AS x
            WHERE x.WorkDate BETWEEN @From AND @To
            GROUP BY x.EmployeeNumber, x.EmployeeName
            ORDER BY x.EmployeeNumber;
            """;

        using var connection = _db.Create();
        return (await connection.QueryAsync<PayrollRow>(sql, new { From = from, To = to })).ToList();
    }

    public async Task<List<PayrollDetailRow>> GetPayrollDetailAsync(DateTime from, DateTime to)
    {
        const string sql = """
            SELECT
                x.EmployeeNumber, x.EmployeeName, x.ProjectNumber, x.ProjectName,
                x.PhaseCode, x.TaskName, x.LaborCode,
                SUM(x.Hours) AS Hours
            FROM dbo.vw_ExportableEntries AS x
            WHERE x.WorkDate BETWEEN @From AND @To
            GROUP BY x.EmployeeNumber, x.EmployeeName, x.ProjectNumber, x.ProjectName,
                     x.PhaseCode, x.TaskName, x.LaborCode
            ORDER BY x.EmployeeNumber, x.ProjectNumber, x.PhaseCode, x.TaskName;
            """;

        using var connection = _db.Create();
        return (await connection.QueryAsync<PayrollDetailRow>(sql, new { From = from, To = to })).ToList();
    }

    /// <summary>How much is being left out of the export for the period, and for which reason.</summary>
    public async Task<HeldBackSummary> GetHeldBackAsync(DateTime from, DateTime to)
    {
        // Approved lines that are not in vw_ExportableEntries can only be
        // missing for one reason: an open flag.
        const string sql = """
            SELECT
                ISNULL(SUM(CASE WHEN d.Status = 'Submitted' THEN d.Hours END), 0)          AS HoursAwaitingApproval,
                ISNULL(SUM(CASE WHEN d.Status = 'Approved'  THEN d.Hours END), 0)          AS HoursHeldByFlags,
                ISNULL(SUM(CASE WHEN d.Status = 'Approved'  THEN d.BillableAmount END), 0) AS AmountHeldByFlags
            FROM dbo.vw_EntryDetails AS d
            WHERE d.WorkDate BETWEEN @From AND @To
              AND d.Status IN ('Submitted', 'Approved')
              AND NOT EXISTS (SELECT 1 FROM dbo.vw_ExportableEntries AS x WHERE x.EntryId = d.EntryId);
            """;

        using var connection = _db.Create();
        return await connection.QuerySingleAsync<HeldBackSummary>(sql, new { From = from, To = to });
    }

    /// <summary>
    /// One row per client project with hours in the period. Pass a project
    /// to get just that one (the draft invoice does).
    /// </summary>
    public async Task<List<InvoiceSummaryRow>> GetInvoiceListAsync(DateTime from, DateTime to, int? projectId = null)
    {
        const string sql = """
            SELECT
                pr.ProjectId, pr.ProjectNumber, pr.ProjectName, pr.ClientName,
                CONCAT(pm.FirstName, ' ', pm.LastName) AS ProjectManagerName,
                ISNULL(ready.Hours, 0)  AS Hours,
                ISNULL(ready.Amount, 0) AS Amount,
                ISNULL(held.Hours, 0)   AS HeldHours,
                ISNULL(held.Amount, 0)  AS HeldAmount
            FROM dbo.Projects AS pr
            JOIN dbo.Employees AS pm ON pm.EmployeeId = pr.ProjectManagerId
            -- hours that go on the invoice
            OUTER APPLY
                (SELECT SUM(x.Hours) AS Hours, SUM(x.BillableAmount) AS Amount
                 FROM dbo.vw_ExportableEntries AS x
                 WHERE x.ProjectId = pr.ProjectId
                   AND x.WorkDate BETWEEN @From AND @To) AS ready
            -- hours that are left off: not approved yet, or flagged
            OUTER APPLY
                (SELECT SUM(d.Hours) AS Hours, SUM(d.BillableAmount) AS Amount
                 FROM dbo.vw_EntryDetails AS d
                 WHERE d.ProjectId = pr.ProjectId
                   AND d.WorkDate BETWEEN @From AND @To
                   AND d.Status IN ('Submitted', 'Approved')
                   AND NOT EXISTS (SELECT 1 FROM dbo.vw_ExportableEntries AS x WHERE x.EntryId = d.EntryId)) AS held
            WHERE pr.ChargeType = 'Regular'
              AND (@ProjectId IS NULL OR pr.ProjectId = @ProjectId)
              AND (ready.Hours > 0 OR held.Hours > 0)
            ORDER BY pr.ProjectNumber;
            """;

        using var connection = _db.Create();
        var rows = await connection.QueryAsync<InvoiceSummaryRow>(sql, new { From = from, To = to, ProjectId = projectId });
        return rows.ToList();
    }

    /// <summary>Everything for one project's draft invoice. Null if the project has nothing in the period.</summary>
    public async Task<DraftInvoice?> GetDraftInvoiceAsync(int projectId, DateTime from, DateTime to)
    {
        var project = (await GetInvoiceListAsync(from, to, projectId)).FirstOrDefault();
        if (project == null)
        {
            return null;
        }

        // Grouped by rate as well as labor code: if the rate table changes
        // part-way through the period, the two rates get a line each.
        const string linesSql = """
            SELECT x.LaborCode, x.LaborCodeDescription, x.HourlyRate,
                   SUM(x.Hours) AS Hours, SUM(x.BillableAmount) AS Amount
            FROM dbo.vw_ExportableEntries AS x
            WHERE x.ProjectId = @ProjectId
              AND x.WorkDate BETWEEN @From AND @To
            GROUP BY x.LaborCode, x.LaborCodeDescription, x.HourlyRate
            ORDER BY x.HourlyRate DESC, x.LaborCode;
            """;

        const string phasesSql = """
            SELECT x.PhaseCode, x.PhaseName, SUM(x.Hours) AS Hours, SUM(x.BillableAmount) AS Amount
            FROM dbo.vw_ExportableEntries AS x
            WHERE x.ProjectId = @ProjectId
              AND x.WorkDate BETWEEN @From AND @To
            GROUP BY x.PhaseCode, x.PhaseName
            ORDER BY x.PhaseCode;
            """;

        var parameters = new { ProjectId = projectId, From = from, To = to };

        using var connection = _db.Create();
        return new DraftInvoice
        {
            Project = project,
            From = from,
            To = to,
            Lines = (await connection.QueryAsync<InvoiceLine>(linesSql, parameters)).ToList(),
            Phases = (await connection.QueryAsync<InvoicePhaseLine>(phasesSql, parameters)).ToList()
        };
    }
}
