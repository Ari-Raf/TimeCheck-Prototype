using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using TimeCheck.Web.Export;
using TimeCheck.Web.Shared;

namespace TimeCheck.Web.Pages;

public class ExportModel : PageModel
{
    private const string ExcelContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private readonly ExportQueries _queries;
    private readonly string _firmName;

    public ExportModel(ExportQueries queries, IConfiguration configuration)
    {
        _queries = queries;
        _firmName = configuration["FirmName"] ?? "Sample Engineering Firm";
    }

    // The period lives in the address bar (?from=2026-10-12&to=2026-11-20),
    // so the download links can carry the same dates as the screen.
    [BindProperty(SupportsGet = true)]
    public DateTime? From { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateTime? To { get; set; }

    public bool HasPeriod => From != null && To != null;

    public List<PayrollRow> Payroll { get; private set; } = new();
    public List<InvoiceSummaryRow> Invoices { get; private set; } = new();
    public HeldBackSummary HeldBack { get; private set; } = new();

    public async Task OnGetAsync()
    {
        await UseDefaultPeriodIfMissingAsync();
        if (!HasPeriod)
        {
            return;   // nothing has been approved yet, so there is nothing to show
        }

        Payroll = await _queries.GetPayrollAsync(From!.Value, To!.Value);
        Invoices = await _queries.GetInvoiceListAsync(From.Value, To.Value);
        HeldBack = await _queries.GetHeldBackAsync(From.Value, To.Value);
    }

    /// <summary>The "Download payroll summary" button: builds the Excel file and sends it.</summary>
    public async Task<IActionResult> OnGetPayrollAsync()
    {
        await UseDefaultPeriodIfMissingAsync();
        if (!HasPeriod)
        {
            return RedirectToPage();
        }

        var summary = await _queries.GetPayrollAsync(From!.Value, To!.Value);
        var detail = await _queries.GetPayrollDetailAsync(From.Value, To.Value);
        var file = PayrollWorkbook.Build(_firmName, From.Value, To.Value, summary, detail);

        return File(file, ExcelContentType,
            $"payroll-summary-{Display.IsoDate(From.Value)}-to-{Display.IsoDate(To.Value)}.xlsx");
    }

    /// <summary>The "Draft invoice" link on each project: builds the PDF and sends it.</summary>
    public async Task<IActionResult> OnGetInvoiceAsync(int projectId)
    {
        await UseDefaultPeriodIfMissingAsync();
        if (!HasPeriod)
        {
            return RedirectToPage();
        }

        var invoice = await _queries.GetDraftInvoiceAsync(projectId, From!.Value, To!.Value);
        if (invoice == null || invoice.Lines.Count == 0)
        {
            return NotFound("This project has no approved, unflagged hours in the period.");
        }

        var file = DraftInvoicePdf.Build(_firmName, invoice);

        return File(file, "application/pdf",
            $"draft-invoice-{invoice.Project.ProjectNumber}-{Display.IsoDate(From.Value)}-to-{Display.IsoDate(To.Value)}.pdf");
    }

    /// <summary>With no dates chosen, show everything that is ready to export.</summary>
    private async Task UseDefaultPeriodIfMissingAsync()
    {
        if (HasPeriod)
        {
            return;
        }

        var (first, last) = await _queries.GetExportablePeriodAsync();
        From ??= first;
        To ??= last;
    }
}
