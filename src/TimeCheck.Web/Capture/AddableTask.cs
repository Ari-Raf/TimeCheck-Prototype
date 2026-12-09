namespace TimeCheck.Web.Capture;

/// <summary>
/// One choice in the "Add a row" picker on the Capture screen: a task on an
/// open phase of an open project.
/// </summary>
public class AddableTask
{
    public int TaskId { get; set; }

    public string ProjectNumber { get; set; } = "";
    public string ProjectName { get; set; } = "";
    public string PhaseCode { get; set; } = "";
    public string PhaseName { get; set; } = "";
    public string TaskCode { get; set; } = "";
    public string TaskName { get; set; } = "";

    /// <summary>True for General Office and Time Off, which everyone can charge to.</summary>
    public bool IsOverhead { get; set; }

    /// <summary>True when the employee is assigned to the project.</summary>
    public bool IsAssigned { get; set; }

    /// <summary>The heading the task is listed under in the picker.</summary>
    public string ProjectLabel =>
        $"{ProjectNumber} {ProjectName}" + (IsOverhead || IsAssigned ? "" : " (not assigned)");

    public string TaskLabel => $"{PhaseCode} {PhaseName} · {TaskCode} {TaskName}";
}
