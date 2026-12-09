using Dapper;
using Microsoft.Data.SqlClient;

namespace TimeCheck.Web.Import;

/// <summary>
/// A file names things the way people do ("1012", "24-118", phase "02"),
/// but a timesheet line stores ID numbers. This class loads the small
/// reference tables once per import so each row can be translated without
/// a database call per row.
/// </summary>
public class ImportLookups
{
    private Dictionary<string, int> _employees = new();
    private Dictionary<string, int> _projects = new();
    private Dictionary<string, int> _laborCodes = new();
    private Dictionary<(int ProjectId, string PhaseCode), int> _phases = new();
    private Dictionary<(int PhaseId, string TaskCode), int> _tasks = new();

    public static async Task<ImportLookups> LoadAsync(SqlConnection connection)
    {
        var employees = await connection.QueryAsync<(string Number, int Id)>(
            "SELECT EmployeeNumber, EmployeeId FROM dbo.Employees;");
        var projects = await connection.QueryAsync<(string Number, int Id)>(
            "SELECT ProjectNumber, ProjectId FROM dbo.Projects;");
        var laborCodes = await connection.QueryAsync<(string Code, int Id)>(
            "SELECT Code, LaborCodeId FROM dbo.LaborCodes;");
        var phases = await connection.QueryAsync<(int ProjectId, string Code, int Id)>(
            "SELECT ProjectId, PhaseCode, PhaseId FROM dbo.Phases;");
        var tasks = await connection.QueryAsync<(int PhaseId, string Code, int Id)>(
            "SELECT PhaseId, TaskCode, TaskId FROM dbo.Tasks;");

        // Codes are matched without regard to capitals: "peng" finds "PENG".
        return new ImportLookups
        {
            _employees = employees.ToDictionary(row => row.Number, row => row.Id, StringComparer.OrdinalIgnoreCase),
            _projects = projects.ToDictionary(row => row.Number, row => row.Id, StringComparer.OrdinalIgnoreCase),
            _laborCodes = laborCodes.ToDictionary(row => row.Code, row => row.Id, StringComparer.OrdinalIgnoreCase),
            _phases = phases.ToDictionary(row => (row.ProjectId, row.Code.ToUpperInvariant()), row => row.Id),
            _tasks = tasks.ToDictionary(row => (row.PhaseId, row.Code.ToUpperInvariant()), row => row.Id)
        };
    }

    // Each of these returns null when there is no match.

    public int? EmployeeId(string employeeNumber) => Find(_employees, employeeNumber);

    public int? ProjectId(string projectNumber) => Find(_projects, projectNumber);

    public int? LaborCodeId(string laborCode) => Find(_laborCodes, laborCode);

    public int? PhaseId(int projectId, string phaseCode)
    {
        return _phases.TryGetValue((projectId, phaseCode.ToUpperInvariant()), out var id) ? id : null;
    }

    public int? TaskId(int phaseId, string taskCode)
    {
        return _tasks.TryGetValue((phaseId, taskCode.ToUpperInvariant()), out var id) ? id : null;
    }

    private static int? Find(Dictionary<string, int> lookup, string key)
    {
        return lookup.TryGetValue(key, out var id) ? id : null;
    }
}
