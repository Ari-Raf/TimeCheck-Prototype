using System.Globalization;
using System.Text;

namespace TimeCheck.Web.Capture;

/// <summary>
/// Builds a small .ics file for the week on screen, so the calendar upload
/// can be tried without having a calendar export to hand. The sample week
/// moves with today's date, so the file is made on request and not kept in
/// the repository.
/// </summary>
public static class SampleCalendarFile
{
    /// <param name="weekStart">Monday of the week the events should fall in.</param>
    /// <param name="projectNumbers">Up to two projects the employee is assigned to.</param>
    public static string Build(DateTime weekStart, List<string> projectNumbers)
    {
        var file = new StringBuilder();
        file.AppendLine("BEGIN:VCALENDAR");
        file.AppendLine("VERSION:2.0");
        file.AppendLine("PRODID:-//TimeCheck//Sample calendar//EN");

        // Thursday 10:00 to 11:30, on the first project.
        if (projectNumbers.Count > 0)
        {
            AppendEvent(file, 1, weekStart.AddDays(3).AddHours(10), 90,
                        $"{projectNumbers[0]} Site meeting with contractor");
        }

        // Friday 2:00 to 3:00, on the second project.
        if (projectNumbers.Count > 1)
        {
            AppendEvent(file, 2, weekStart.AddDays(4).AddHours(14), 60,
                        $"{projectNumbers[1]} Client review call");
        }

        // Wednesday lunch. No project number, so TimeCheck should not turn it into hours.
        AppendEvent(file, 3, weekStart.AddDays(2).AddHours(12), 60, "Lunch with a friend");

        file.AppendLine("END:VCALENDAR");
        return file.ToString();
    }

    private static void AppendEvent(StringBuilder file, int number, DateTime start, int minutes, string summary)
    {
        const string format = "yyyyMMdd'T'HHmmss";

        file.AppendLine("BEGIN:VEVENT");
        file.AppendLine($"UID:timecheck-sample-{number}@example.invalid");
        file.AppendLine($"DTSTAMP:{DateTime.UtcNow.ToString(format, CultureInfo.InvariantCulture)}Z");
        file.AppendLine($"DTSTART:{start.ToString(format, CultureInfo.InvariantCulture)}");
        file.AppendLine($"DTEND:{start.AddMinutes(minutes).ToString(format, CultureInfo.InvariantCulture)}");
        file.AppendLine($"SUMMARY:{summary}");
        file.AppendLine("END:VEVENT");
    }
}
