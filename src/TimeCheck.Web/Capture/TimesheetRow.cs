namespace TimeCheck.Web.Capture;

/// <summary>
/// One row of the timesheet grid: a project / phase / task / labor code,
/// with a cell for each day from Monday to Sunday.
/// </summary>
public class TimesheetRow
{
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

    /// <summary>Seven cells, index 0 = Monday.</summary>
    public TimesheetCell[] Cells { get; } =
        Enumerable.Range(0, 7).Select(day => new TimesheetCell()).ToArray();

    /// <summary>True when part of the row came from a calendar event.</summary>
    public bool SuggestedFromCalendar { get; set; }

    /// <summary>True when part of the row came from assignments and last week's timesheet.</summary>
    public bool SuggestedFromAssignment { get; set; }

    /// <summary>True when a project manager sent part of the row back for correction.</summary>
    public bool SentBack { get; set; }

    public string? SentBackReason { get; set; }

    /// <summary>True when the employee added part of the row themselves and has not confirmed it yet.</summary>
    public bool AddedByHand { get; set; }

    /// <summary>True when every line in the row has been approved.</summary>
    public bool AllApproved { get; set; }

    public decimal TotalHours => Cells.Sum(cell => cell.TotalHours);

    /// <summary>A row with any Draft hours still needs the employee: it gets Confirm and Edit.</summary>
    public bool NeedsConfirming => Cells.Any(cell => cell.HasDraft);
}
