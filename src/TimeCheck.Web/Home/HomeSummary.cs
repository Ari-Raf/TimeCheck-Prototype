namespace TimeCheck.Web.Home;

/// <summary>The handful of figures the Home page shows under each stage.</summary>
public class HomeSummary
{
    public int Employees { get; set; }
    public int ClientProjects { get; set; }
    public int TimesheetLines { get; set; }
    public int CalendarEvents { get; set; }
    public int PlantedMistakes { get; set; }

    /// <summary>Monday of the newest week that has timesheet lines. Null when nothing is loaded.</summary>
    public DateTime? SampleWeekStart { get; set; }

    // Capture
    public int TimesheetsWithSuggestions { get; set; }
    public decimal SuggestedHours { get; set; }

    // Check
    public int OpenFlags { get; set; }
    public decimal BillingAtRisk { get; set; }

    // Export
    public decimal HoursReadyToExport { get; set; }
    public decimal AmountReadyToInvoice { get; set; }
}
