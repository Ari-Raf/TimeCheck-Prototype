namespace TimeCheck.Web.Check;

/// <summary>One bar in the "flags by rule" chart.</summary>
public class RuleCount
{
    public string RuleCode { get; set; } = "";
    public int OpenFlags { get; set; }
}
