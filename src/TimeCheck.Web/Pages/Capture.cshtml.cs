using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using TimeCheck.Web.Capture;
using TimeCheck.Web.Check;
using TimeCheck.Web.Shared;

namespace TimeCheck.Web.Pages;

public class CaptureModel : PageModel
{
    private readonly CaptureQueries _queries;
    private readonly CheckQueries _audit;

    public CaptureModel(CaptureQueries queries, CheckQueries audit)
    {
        _queries = queries;
        _audit = audit;
    }

    // Which timesheet is on screen. Both live in the address bar
    // (?employee=12&week=2026-12-07) so every button comes back to the same one.
    [BindProperty(SupportsGet = true)]
    public int? Employee { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateTime? Week { get; set; }

    // ?allProjects=true makes the "Add a row" picker list every open client
    // project, not only the ones the employee is assigned to.
    [BindProperty(SupportsGet = true)]
    public bool AllProjects { get; set; }

    [TempData]
    public string? Message { get; set; }

    [TempData]
    public string? Problem { get; set; }

    public List<PersonOption> Employees { get; private set; } = new();
    public TimesheetWeek Timesheet { get; private set; } = TimesheetWeek.Build(DateTime.Today, new List<WeekEntry>());
    public List<CalendarEventRow> CalendarEvents { get; private set; } = new();
    public List<AddableTask> AddableTasks { get; private set; } = new();

    public DateTime WeekStart => Timesheet.WeekStart;

    public async Task OnGetAsync()
    {
        Employees = await _queries.GetEmployeesAsync();
        await UseDefaultsAsync();

        if (Employee == null)
        {
            return;   // nothing loaded yet
        }

        var entries = await _queries.GetWeekEntriesAsync(Employee.Value, Week!.Value);
        Timesheet = TimesheetWeek.Build(Week.Value, entries);
        CalendarEvents = await _queries.GetCalendarEventsAsync(Employee.Value, Week.Value);
        AddableTasks = await _queries.GetAddableTasksAsync(Employee.Value, AllProjects);
    }

    /// <summary>Confirm on one row: its suggested hours become submitted hours.</summary>
    public async Task<IActionResult> OnPostConfirmRowAsync(TimesheetLineKey line)
    {
        await UseDefaultsAsync();
        if (Employee == null) return RedirectToPage();

        var linesConfirmed = await _queries.ConfirmRowAsync(Employee.Value, Week!.Value, line);

        // Check runs straight after Capture: confirmed hours are audited at once.
        await _audit.RunAuditAsync();

        Message = $"Row confirmed ({linesConfirmed} {(linesConfirmed == 1 ? "day" : "days")}) and audited.";
        return BackToTimesheet();
    }

    public async Task<IActionResult> OnPostConfirmWeekAsync()
    {
        await UseDefaultsAsync();
        if (Employee == null) return RedirectToPage();

        var linesConfirmed = await _queries.ConfirmWeekAsync(Employee.Value, Week!.Value);
        await _audit.RunAuditAsync();

        Message = linesConfirmed == 0
            ? "Nothing to confirm: this week has no suggested hours."
            : $"Week confirmed ({linesConfirmed} timesheet lines) and audited. Any problems are on the Check screen.";
        return BackToTimesheet();
    }

    /// <summary>Save on an edited row: store the changed hours, then confirm the row.</summary>
    public async Task<IActionResult> OnPostSaveRowAsync(TimesheetLineKey line, decimal?[] hours)
    {
        await UseDefaultsAsync();
        if (Employee == null) return RedirectToPage();

        if (hours.Length != 7 || hours.Any(value => value is < 0 or > 24))
        {
            Problem = "Hours must be between 0 and 24 for each day. Nothing was saved.";
            return BackToTimesheet();
        }

        // An empty box means no hours that day.
        var draftHours = hours.Select(value => value ?? 0).ToArray();

        await _queries.SaveRowAsync(Employee.Value, Week!.Value, line, draftHours);
        await _queries.ConfirmRowAsync(Employee.Value, Week.Value, line);
        await _audit.RunAuditAsync();

        Message = "Row saved, confirmed and audited.";
        return BackToTimesheet();
    }

    /// <summary>
    /// Add a row: hours the pre-fill did not suggest. The row is saved as a
    /// draft, so it shows up in the grid with Confirm and Edit like any other
    /// row, and it is audited when it is confirmed.
    /// </summary>
    public async Task<IActionResult> OnPostAddRowAsync(int? taskId, decimal?[] newHours, string? comment)
    {
        await UseDefaultsAsync();
        if (Employee == null) return RedirectToPage();

        if (taskId == null)
        {
            Problem = "Choose a project, phase and task for the new row.";
            return BackToTimesheet();
        }

        if (newHours.Length != 7 || newHours.Any(value => value is < 0 or > 24))
        {
            Problem = "Hours must be between 0 and 24 for each day. Nothing was added.";
            return BackToTimesheet();
        }

        // An empty box means no hours that day.
        var hours = newHours.Select(value => value ?? 0).ToArray();
        if (hours.All(value => value == 0))
        {
            Problem = "Type hours for at least one day. Nothing was added.";
            return BackToTimesheet();
        }

        // The browser only sends a task number. Everything else about the row
        // is looked up here, so a made-up request cannot put hours on a
        // closed phase or under a labor code of its own choosing.
        var line = await _queries.FindOpenTaskAsync(Employee.Value, taskId.Value);
        if (line == null)
        {
            Problem = "That task is not open for time. Nothing was added.";
            return BackToTimesheet();
        }

        // One line per task per day. A second one would be a duplicate.
        var daysAlreadyThere = await _queries.GetDaysAlreadyOnTaskAsync(Employee.Value, Week!.Value, line.TaskId);
        var clashes = daysAlreadyThere
            .Where(day => hours[(day.Date - Week.Value.Date).Days] > 0)
            .Select(day => day.ToString("ddd", System.Globalization.CultureInfo.InvariantCulture))
            .ToList();
        if (clashes.Count > 0)
        {
            Problem = $"That task already has hours on {string.Join(", ", clashes)}. "
                    + "Change them with Edit on its row, or pick other days. Nothing was added.";
            return BackToTimesheet();
        }

        // A comment of only spaces is stored as no comment at all.
        comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        if (comment != null && comment.Length > 400)
        {
            comment = comment.Substring(0, 400);
        }

        var linesAdded = await _queries.AddRowAsync(Employee.Value, Week.Value, line, hours, comment);

        Message = $"Row added ({linesAdded} {(linesAdded == 1 ? "day" : "days")}). "
                + "It is a draft until you confirm it, like the suggested rows.";
        return BackToTimesheet();
    }

    /// <summary>Refresh suggestions: run the Capture stage again for this week.</summary>
    public async Task<IActionResult> OnPostRefreshAsync()
    {
        await UseDefaultsAsync();
        if (Employee == null) return RedirectToPage();

        await _queries.SuggestWeekAsync(Week!.Value, Employee.Value);

        Message = "Suggestions refreshed from the calendar and last week's timesheet. Confirmed hours were not touched.";
        return BackToTimesheet();
    }

    /// <summary>Upload an .ics file: add its events to the calendar, then pre-fill again.</summary>
    public async Task<IActionResult> OnPostUploadCalendarAsync(IFormFile? calendarFile)
    {
        await UseDefaultsAsync();
        if (Employee == null) return RedirectToPage();

        if (calendarFile == null || calendarFile.Length == 0)
        {
            Problem = "Choose an .ics file first.";
            return BackToTimesheet();
        }

        // A calendar export is small. This stops a wrong file from being read into memory.
        if (calendarFile.Length > 2_000_000)
        {
            Problem = "That file is larger than 2 MB, which is too big to be a calendar export.";
            return BackToTimesheet();
        }

        string fileText;
        using (var reader = new StreamReader(calendarFile.OpenReadStream()))
        {
            fileText = await reader.ReadToEndAsync();
        }

        var events = IcsParser.Parse(fileText);
        if (events.Count == 0)
        {
            Problem = "No events with a start time were found in that file. Is it an .ics calendar file?";
            return BackToTimesheet();
        }

        var (added, matched) = await _queries.AddCalendarEventsAsync(Employee.Value, events);

        // Pre-fill every week the file touched, not only the one on screen.
        var weeksTouched = events.Select(calendarEvent => WeekDates.MondayOf(calendarEvent.Start)).Distinct();
        foreach (var weekStart in weeksTouched)
        {
            await _queries.SuggestWeekAsync(weekStart, Employee.Value);
        }

        Message = $"{added} calendar {(added == 1 ? "event" : "events")} added, {matched} with a project number. "
                + "The timesheet has been pre-filled again.";
        if (added < events.Count)
        {
            Message += $" {events.Count - added} already on the calendar {(events.Count - added == 1 ? "was" : "were")} skipped.";
        }

        return BackToTimesheet();
    }

    /// <summary>Download a sample .ics file for the week on screen.</summary>
    public async Task<IActionResult> OnGetSampleCalendarAsync()
    {
        await UseDefaultsAsync();
        if (Employee == null) return RedirectToPage();

        var projectNumbers = await _queries.GetSampleProjectNumbersAsync(Employee.Value);
        var fileText = SampleCalendarFile.Build(Week!.Value, projectNumbers);

        return File(System.Text.Encoding.UTF8.GetBytes(fileText), "text/calendar", "sample-calendar.ics");
    }

    /// <summary>
    /// Fills in the employee and week when the address bar does not name them:
    /// the first employee in the list, and the newest week that has data.
    /// </summary>
    private async Task UseDefaultsAsync()
    {
        if (Employee == null)
        {
            var employees = Employees.Count > 0 ? Employees : await _queries.GetEmployeesAsync();
            Employee = employees.FirstOrDefault()?.EmployeeId;
        }

        Week ??= await _queries.GetLatestWeekStartAsync() ?? DateTime.Today;

        // Whatever date was asked for, show the week it falls in.
        Week = WeekDates.MondayOf(Week.Value);
    }

    private IActionResult BackToTimesheet()
    {
        return RedirectToPage(new { employee = Employee, week = Display.IsoDate(Week!.Value) });
    }
}
