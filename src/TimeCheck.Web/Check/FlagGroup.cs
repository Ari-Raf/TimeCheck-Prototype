namespace TimeCheck.Web.Check;

/// <summary>The open flags belonging to one project manager, as one block of the Check screen's table.</summary>
public class FlagGroup
{
    public string ProjectManagerName { get; set; } = "";
    public List<FlagRow> Flags { get; set; } = new();

    /// <summary>
    /// Dollars at risk for the group. A timesheet line flagged by two rules is
    /// counted once, at the larger amount, the same way the tile at the top does.
    /// </summary>
    public decimal DollarsAtRisk
    {
        get
        {
            return Flags
                .GroupBy(flag => flag.EntryId.HasValue ? $"line {flag.EntryId}" : $"flag {flag.FlagId}")
                .Sum(sameLine => sameLine.Max(flag => flag.DollarsAtRisk));
        }
    }
}
