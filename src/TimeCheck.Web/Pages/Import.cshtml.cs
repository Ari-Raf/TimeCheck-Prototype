using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;
using TimeCheck.Web.Import;

namespace TimeCheck.Web.Pages;

public class ImportModel : PageModel
{
    private const long MaxFileBytes = 2 * 1024 * 1024;

    private readonly TimesheetImporter _importer;
    private readonly SampleCsvFile _sampleFile;

    public ImportModel(TimesheetImporter importer, SampleCsvFile sampleFile)
    {
        _importer = importer;
        _sampleFile = sampleFile;
    }

    /// <summary>Filled in after an upload; null when the page is first opened.</summary>
    public ImportResult? Result { get; private set; }

    /// <summary>Why the file could not be read at all, if it could not.</summary>
    public string? Problem { get; private set; }

    public void OnGet()
    {
    }

    public async Task OnPostAsync(IFormFile? csvFile)
    {
        if (csvFile == null || csvFile.Length == 0)
        {
            Problem = "Choose a CSV file first.";
            return;
        }

        if (csvFile.Length > MaxFileBytes)
        {
            Problem = "That file is larger than 2 MB, which is the limit for this prototype.";
            return;
        }

        string csvText;
        using (var reader = new StreamReader(csvFile.OpenReadStream()))
        {
            csvText = await reader.ReadToEndAsync();
        }

        try
        {
            // The importer is handed "a timesheet source", not "a CSV file".
            // This line is the only place that knows the source is a CSV.
            ITimesheetSource source = new CsvTimesheetSource(csvText, csvFile.FileName);
            Result = await _importer.ImportAsync(source);
        }
        catch (FormatException problem)
        {
            Problem = problem.Message;
        }
    }

    /// <summary>The "Download a sample CSV" link.</summary>
    public async Task<IActionResult> OnGetSampleAsync()
    {
        try
        {
            var csvText = await _sampleFile.BuildAsync();
            return File(Encoding.UTF8.GetBytes(csvText), "text/csv", "timecheck-sample-import.csv");
        }
        catch (SqlException)
        {
            // The sample file is written from the sample data, so that has to be loaded first.
            Problem = "Load the sample week on the Home page first. The sample file is built from that data.";
            return Page();
        }
    }
}
