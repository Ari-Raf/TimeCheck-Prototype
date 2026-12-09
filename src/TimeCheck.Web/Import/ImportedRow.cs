namespace TimeCheck.Web.Import;

/// <summary>
/// One timesheet line as it arrived from a source: all text, nothing checked
/// yet. The properties match the columns documented on the Import screen.
/// </summary>
public class ImportedRow
{
    /// <summary>The row's position in the source (the header is row 1), used in "row 7 was rejected" messages.</summary>
    public int RowNumber { get; set; }

    public string EmployeeNumber { get; set; } = "";
    public string ProjectNumber { get; set; } = "";
    public string PhaseCode { get; set; } = "";
    public string TaskCode { get; set; } = "";
    public string LaborCode { get; set; } = "";
    public string WorkDate { get; set; } = "";
    public string Hours { get; set; } = "";
    public string Comment { get; set; } = "";
    public string EnteredAt { get; set; } = "";
}
