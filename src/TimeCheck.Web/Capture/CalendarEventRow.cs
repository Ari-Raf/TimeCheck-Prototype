namespace TimeCheck.Web.Capture;

/// <summary>One calendar event in the list under the timesheet grid.</summary>
public class CalendarEventRow
{
    public string Subject { get; set; } = "";
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }

    /// <summary>The project the event was matched to. Null when the subject names no project.</summary>
    public string? ProjectNumber { get; set; }
}
