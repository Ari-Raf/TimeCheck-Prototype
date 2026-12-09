namespace TimeCheck.Web.Import;

/// <summary>What happened to one import: how many lines went in, which were turned away and why.</summary>
public class ImportResult
{
    public string SourceDescription { get; set; } = "";
    public int RowsRead { get; set; }
    public int RowsImported { get; set; }
    public decimal HoursImported { get; set; }

    /// <summary>Open flags the audit raised on the lines that were just imported.</summary>
    public int FlagsRaised { get; set; }

    public List<RejectedRow> Rejected { get; set; } = new();
}

/// <summary>A row that was not imported, with the reason in plain words.</summary>
public class RejectedRow
{
    public int RowNumber { get; set; }
    public string Summary { get; set; } = "";   // enough of the row to recognise it
    public string Reason { get; set; } = "";
}
