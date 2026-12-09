using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using TimeCheck.Web.Check;
using TimeCheck.Web.Shared;

namespace TimeCheck.Web.Pages;

public class CheckModel : PageModel
{
    private readonly CheckQueries _queries;

    public CheckModel(CheckQueries queries)
    {
        _queries = queries;
    }

    // The two filters live in the address bar (?pm=3&rule=Duplicate), so a
    // filtered view can be bookmarked and survives every button click.
    [BindProperty(SupportsGet = true)]
    public int? Pm { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Rule { get; set; }

    // TempData carries a one-line message across the redirect after a button click.
    [TempData]
    public string? Message { get; set; }

    [TempData]
    public int? SentBackEmployeeId { get; set; }

    // Kept as a date, not text: TempData turns text that looks like a date
    // back into a date on the next request, which then cannot be read as text.
    [TempData]
    public DateTime? SentBackWeek { get; set; }

    public List<PersonOption> ProjectManagers { get; private set; } = new();
    public CheckSummary Summary { get; private set; } = new();
    public List<RuleCount> FlagsByRule { get; private set; } = new();
    public List<ScorecardRow> Scorecard { get; private set; } = new();

    /// <summary>The open flags, one group per project manager.</summary>
    public List<FlagGroup> FlagGroups { get; private set; } = new();

    public async Task OnGetAsync()
    {
        ProjectManagers = await _queries.GetProjectManagersAsync();
        Summary = await _queries.GetSummaryAsync(Pm, Rule);
        FlagsByRule = await _queries.GetOpenFlagsByRuleAsync(Pm);
        Scorecard = await _queries.GetScorecardAsync();

        var flags = await _queries.GetOpenFlagsAsync(Pm, Rule);

        // The query already sorts by project manager, so grouping keeps that order.
        // A whole-day flag has no project, so no project manager: the name comes
        // back as a single space.
        FlagGroups = flags
            .GroupBy(flag => string.IsNullOrWhiteSpace(flag.ProjectManagerName)
                ? "Not tied to a project"
                : flag.ProjectManagerName)
            .Select(group => new FlagGroup { ProjectManagerName = group.Key, Flags = group.ToList() })
            .ToList();
    }

    public async Task<IActionResult> OnPostFixAsync(int flagId)
    {
        var flag = await _queries.GetFlagAsync(flagId);
        await _queries.FixAsync(flagId);

        if (flag != null)
        {
            var week = WeekDates.MondayOf(flag.WorkDate);
            Message = $"Sent back to {flag.EmployeeName} to correct (week of {Display.ShortDate(week)}). "
                    + "The hours stay off payroll and invoices until they are confirmed again.";
            SentBackEmployeeId = flag.EmployeeId;
            SentBackWeek = week;
        }

        return RedirectToPage(new { pm = Pm, rule = Rule });
    }

    public async Task<IActionResult> OnPostDismissAsync(int flagId)
    {
        await _queries.DismissAsync(flagId);
        Message = "Flag dismissed. The hours stand as entered and this will not be raised again.";
        return RedirectToPage(new { pm = Pm, rule = Rule });
    }

    public async Task<IActionResult> OnPostRunAuditAsync()
    {
        await _queries.RunAuditAsync();
        Message = "Audit complete. Every submitted and approved line was checked again.";
        return RedirectToPage(new { pm = Pm, rule = Rule });
    }

    public async Task<IActionResult> OnPostApproveAsync()
    {
        var linesApproved = await _queries.ApproveUnflaggedHoursAsync(Pm);
        Message = linesApproved == 0
            ? "Nothing to approve: every submitted line either has an open flag or is already approved."
            : $"Approved {linesApproved:N0} timesheet lines with no open flag. They are now ready for Export.";
        return RedirectToPage(new { pm = Pm, rule = Rule });
    }
}
