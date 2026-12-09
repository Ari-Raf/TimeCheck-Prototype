using System.Globalization;

namespace TimeCheck.Web.Capture;

/// <summary>
/// Reads the events out of an .ics calendar file, the format Outlook, Google
/// Calendar and Apple Calendar all export.
///
/// An .ics file is plain text. Each event sits between BEGIN:VEVENT and
/// END:VEVENT, one property per line:
///
///     BEGIN:VEVENT
///     DTSTART:20261210T100000
///     DTEND:20261210T113000
///     SUMMARY:25-019 Site meeting with contractor
///     END:VEVENT
///
/// Only the three properties TimeCheck needs are read. Deliberately not
/// handled: repeating events (RRULE) and all-day events, which are skipped.
/// </summary>
public static class IcsParser
{
    // A time ending in Z is in UTC. The firm works in Ontario, so those are
    // converted to Ontario time. Times without a Z are taken as written.
    private static readonly TimeZoneInfo FirmTimeZone = TimeZoneInfo.FindSystemTimeZoneById("America/Toronto");

    public static List<IcsEvent> Parse(string fileText)
    {
        var events = new List<IcsEvent>();

        string? summary = null;
        DateTime? start = null;
        DateTime? end = null;
        var insideEvent = false;

        foreach (var line in UnfoldLines(fileText))
        {
            if (line == "BEGIN:VEVENT")
            {
                insideEvent = true;
                summary = null;
                start = null;
                end = null;
                continue;
            }

            if (line == "END:VEVENT")
            {
                // An event with no usable start (an all-day event) is skipped.
                if (insideEvent && start != null)
                {
                    // No end time in the file: assume an hour.
                    var eventEnd = end ?? start.Value.AddHours(1);

                    if (eventEnd > start.Value)
                    {
                        events.Add(new IcsEvent
                        {
                            Summary = string.IsNullOrWhiteSpace(summary) ? "(no subject)" : summary,
                            Start = start.Value,
                            End = eventEnd
                        });
                    }
                }

                insideEvent = false;
                continue;
            }

            if (!insideEvent)
            {
                continue;
            }

            // A property line is NAME;parameters:value. Split at the first colon.
            var colon = line.IndexOf(':');
            if (colon < 0)
            {
                continue;
            }

            var nameAndParameters = line.Substring(0, colon);
            var value = line.Substring(colon + 1);
            var name = nameAndParameters.Split(';')[0].ToUpperInvariant();

            if (name == "SUMMARY")
            {
                summary = Unescape(value);
            }
            else if (name == "DTSTART")
            {
                start = ParseDateTime(value);
            }
            else if (name == "DTEND")
            {
                end = ParseDateTime(value);
            }
        }

        return events;
    }

    /// <summary>
    /// Long lines in an .ics file are "folded": continued on the next line,
    /// which then starts with a space or a tab. This joins them back together.
    /// </summary>
    private static List<string> UnfoldLines(string fileText)
    {
        var lines = new List<string>();

        foreach (var rawLine in fileText.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');

            if ((line.StartsWith(' ') || line.StartsWith('\t')) && lines.Count > 0)
            {
                lines[lines.Count - 1] += line.Substring(1);
            }
            else
            {
                lines.Add(line.Trim());
            }
        }

        return lines;
    }

    /// <summary>
    /// Reads "20261210T100000" (local time) or "20261210T150000Z" (UTC).
    /// Returns null for a date with no time, which is an all-day event.
    /// </summary>
    private static DateTime? ParseDateTime(string value)
    {
        value = value.Trim();
        var isUtc = value.EndsWith('Z');
        var digits = value.TrimEnd('Z');

        if (!DateTime.TryParseExact(digits, "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture,
                                    DateTimeStyles.None, out var parsed))
        {
            return null;
        }

        if (isUtc)
        {
            parsed = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(parsed, DateTimeKind.Utc), FirmTimeZone);
        }

        return DateTime.SpecifyKind(parsed, DateTimeKind.Unspecified);
    }

    /// <summary>Commas, semicolons and line breaks inside a subject are written with a backslash in front.</summary>
    private static string Unescape(string value)
    {
        return value
            .Replace("\\n", " ", StringComparison.OrdinalIgnoreCase)
            .Replace("\\,", ",")
            .Replace("\\;", ";")
            .Replace("\\\\", "\\")
            .Trim();
    }
}
