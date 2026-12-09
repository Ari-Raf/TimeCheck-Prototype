namespace TimeCheck.Web.Export;

// The small classes the Export screen passes around. They are kept in one
// file because each is only a list of columns.

/// <summary>One employee's line on the payroll summary.</summary>
public class PayrollRow
{
    public string EmployeeNumber { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public decimal ProjectHours { get; set; }    // client projects
    public decimal OverheadHours { get; set; }   // general office and time off
    public decimal TotalHours { get; set; }
}

/// <summary>One line of the payroll detail sheet: an employee's hours on one task.</summary>
public class PayrollDetailRow
{
    public string EmployeeNumber { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public string ProjectNumber { get; set; } = "";
    public string ProjectName { get; set; } = "";
    public string PhaseCode { get; set; } = "";
    public string TaskName { get; set; } = "";
    public string LaborCode { get; set; } = "";
    public decimal Hours { get; set; }
}

/// <summary>One project in the list of draft invoices.</summary>
public class InvoiceSummaryRow
{
    public int ProjectId { get; set; }
    public string ProjectNumber { get; set; } = "";
    public string ProjectName { get; set; } = "";
    public string ClientName { get; set; } = "";
    public string ProjectManagerName { get; set; } = "";

    /// <summary>Approved hours with no open flag: what the draft invoice bills.</summary>
    public decimal Hours { get; set; }
    public decimal Amount { get; set; }

    /// <summary>Hours left off the invoice because they are not approved yet or have an open flag.</summary>
    public decimal HeldHours { get; set; }
    public decimal HeldAmount { get; set; }
}

/// <summary>One line of a draft invoice: the hours billed under one labor code at one rate.</summary>
public class InvoiceLine
{
    public string LaborCode { get; set; } = "";
    public string LaborCodeDescription { get; set; } = "";
    public decimal HourlyRate { get; set; }
    public decimal Hours { get; set; }
    public decimal Amount { get; set; }
}

/// <summary>The same invoice total, broken down by phase.</summary>
public class InvoicePhaseLine
{
    public string PhaseCode { get; set; } = "";
    public string PhaseName { get; set; } = "";
    public decimal Hours { get; set; }
    public decimal Amount { get; set; }
}

/// <summary>Everything that goes on one draft invoice.</summary>
public class DraftInvoice
{
    public InvoiceSummaryRow Project { get; set; } = new();
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public List<InvoiceLine> Lines { get; set; } = new();
    public List<InvoicePhaseLine> Phases { get; set; } = new();
}

/// <summary>The hours the Export screen is leaving out, and why.</summary>
public class HeldBackSummary
{
    public decimal HoursAwaitingApproval { get; set; }
    public decimal HoursHeldByFlags { get; set; }
    public decimal AmountHeldByFlags { get; set; }
}
