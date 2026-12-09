namespace TimeCheck.Web.Capture;

/// <summary>One timesheet line for one day, as read from vw_EntryDetails for the Capture grid.</summary>
public class WeekEntry
{
    public int EntryId { get; set; }

    public int ProjectId { get; set; }
    public string ProjectNumber { get; set; } = "";
    public string ProjectName { get; set; } = "";

    public int PhaseId { get; set; }
    public string PhaseCode { get; set; } = "";
    public string PhaseName { get; set; } = "";

    public int TaskId { get; set; }
    public string TaskCode { get; set; } = "";
    public string TaskName { get; set; } = "";

    public int LaborCodeId { get; set; }
    public string LaborCode { get; set; } = "";

    public DateTime WorkDate { get; set; }
    public decimal Hours { get; set; }
    public string? Comment { get; set; }

    public string Source { get; set; } = "";
    public string? SuggestedFrom { get; set; }
    public string Status { get; set; } = "";

    /// <summary>Why a project manager sent this line back, when they did.</summary>
    public string? SentBackReason { get; set; }
}
