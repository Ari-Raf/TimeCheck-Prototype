namespace TimeCheck.Web.Capture;

/// <summary>One event read from an uploaded .ics calendar file.</summary>
public class IcsEvent
{
    public string Summary { get; set; } = "";
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
}
