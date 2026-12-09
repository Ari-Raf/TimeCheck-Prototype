namespace TimeCheck.Web.Import;

/// <summary>
/// Reads timesheet lines from the text of a CSV file. The first row must be
/// the column names; the columns can be in any order.
/// </summary>
public class CsvTimesheetSource : ITimesheetSource
{
    /// <summary>The columns every file must have. EnteredAt is the only optional one.</summary>
    public static readonly string[] RequiredColumns =
    {
        "EmployeeNumber", "ProjectNumber", "PhaseCode", "TaskCode", "LaborCode", "WorkDate", "Hours", "Comment"
    };

    private readonly string _csvText;

    public CsvTimesheetSource(string csvText, string fileName)
    {
        _csvText = csvText;
        Description = fileName;
    }

    public string Description { get; }

    public Task<List<ImportedRow>> ReadRowsAsync()
    {
        var lines = CsvText.Parse(_csvText);
        if (lines.Count == 0)
        {
            throw new FormatException("The file is empty.");
        }

        // Work out which position each column is in, from the header row.
        var header = lines[0].Select(name => name.Trim().TrimStart('﻿')).ToList();   // Excel adds an invisible mark at the start of the file

        var missing = RequiredColumns.Where(column => FindColumn(header, column) < 0).ToList();
        if (missing.Count > 0)
        {
            throw new FormatException("The first row must name the columns. Missing: " + string.Join(", ", missing) + ".");
        }

        var rows = new List<ImportedRow>();

        for (var i = 1; i < lines.Count; i++)
        {
            var fields = lines[i];

            rows.Add(new ImportedRow
            {
                RowNumber = i + 1,
                EmployeeNumber = Field(fields, header, "EmployeeNumber"),
                ProjectNumber = Field(fields, header, "ProjectNumber"),
                PhaseCode = Field(fields, header, "PhaseCode"),
                TaskCode = Field(fields, header, "TaskCode"),
                LaborCode = Field(fields, header, "LaborCode"),
                WorkDate = Field(fields, header, "WorkDate"),
                Hours = Field(fields, header, "Hours"),
                Comment = Field(fields, header, "Comment"),
                EnteredAt = Field(fields, header, "EnteredAt")
            });
        }

        // Nothing here waits on anything, but the interface is asynchronous
        // because a source that reads over a network would need to be.
        return Task.FromResult(rows);
    }

    private static int FindColumn(List<string> header, string columnName)
    {
        return header.FindIndex(name => name.Equals(columnName, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The value in the named column, or "" if the column or the field is not there.</summary>
    private static string Field(List<string> fields, List<string> header, string columnName)
    {
        var position = FindColumn(header, columnName);
        return position >= 0 && position < fields.Count ? fields[position].Trim() : "";
    }
}
