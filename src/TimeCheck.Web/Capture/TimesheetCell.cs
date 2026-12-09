namespace TimeCheck.Web.Capture;

/// <summary>
/// One day of one row in the timesheet grid. Usually it holds a single
/// timesheet line, but it can hold two: a confirmed line and a draft copy
/// that a project manager sent back as a duplicate.
/// </summary>
public class TimesheetCell
{
    /// <summary>Hours already submitted or approved. These are locked on the Capture screen.</summary>
    public decimal ConfirmedHours { get; set; }

    /// <summary>Hours still in Draft: suggestions, or lines sent back for correction. These can be edited.</summary>
    public decimal DraftHours { get; set; }

    public bool HasDraft { get; set; }

    /// <summary>The comments of the lines in this cell, shown when the mouse rests on it.</summary>
    public List<string> Comments { get; } = new();

    public decimal TotalHours => ConfirmedHours + DraftHours;
}
