namespace TimeCheck.Web.Capture;

/// <summary>
/// The four values that identify a row of the timesheet grid. The Confirm and
/// Save buttons post these back so the site knows which row was clicked.
/// </summary>
public class TimesheetLineKey
{
    public int ProjectId { get; set; }
    public int PhaseId { get; set; }
    public int TaskId { get; set; }
    public int LaborCodeId { get; set; }
}
