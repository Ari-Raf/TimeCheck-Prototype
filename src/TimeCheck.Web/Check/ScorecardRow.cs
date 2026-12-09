namespace TimeCheck.Web.Check;

/// <summary>One line of the scorecard: how one audit rule did against the planted mistakes.</summary>
public class ScorecardRow
{
    public string RuleCode { get; set; } = "";
    public int Seeded { get; set; }
    public int Caught { get; set; }
    public int Missed { get; set; }
    public int FalsePositives { get; set; }
}
