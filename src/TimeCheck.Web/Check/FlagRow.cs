namespace TimeCheck.Web.Check;

/// <summary>
/// One open flag as the Check screen shows it: the flag itself plus the
/// timesheet line it points at. A flag on a whole day has no timesheet line,
/// so the project, phase and hours are empty for those.
/// </summary>
public class FlagRow
{
    public int FlagId { get; set; }
    public string RuleCode { get; set; } = "";
    public string Severity { get; set; } = "";
    public string Reason { get; set; } = "";
    public decimal DollarsAtRisk { get; set; }

    public int? EntryId { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = "";
    public DateTime WorkDate { get; set; }

    public string? ProjectNumber { get; set; }
    public string? ProjectName { get; set; }
    public string? PhaseCode { get; set; }
    public string? TaskName { get; set; }
    public decimal? Hours { get; set; }

    public int? ProjectManagerId { get; set; }
    public string? ProjectManagerName { get; set; }
}
