namespace TimeCheck.Web.Import;

/// <summary>
/// Somewhere timesheet lines can come from.
///
/// The importer only ever talks to this interface, so it does not know or
/// care where the rows came from. Today there is one source, a CSV file
/// (CsvTimesheetSource). A source that reads from a firm's timesheet system
/// could be added later as another class that implements this interface,
/// and nothing in the importer or the Import screen would have to change.
/// No such source exists in this prototype.
/// </summary>
public interface ITimesheetSource
{
    /// <summary>What to call this source on screen, e.g. the file name.</summary>
    string Description { get; }

    /// <summary>
    /// Reads every row as text, exactly as the source has it. Checking the
    /// values is the importer's job, not the source's.
    /// </summary>
    Task<List<ImportedRow>> ReadRowsAsync();
}
