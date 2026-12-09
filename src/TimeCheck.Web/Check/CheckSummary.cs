namespace TimeCheck.Web.Check;

/// <summary>The figures in the tiles across the top of the Check screen.</summary>
public class CheckSummary
{
    public decimal BillingAtRisk { get; set; }
    public int EntriesFlagged { get; set; }
    public int ProjectsAffected { get; set; }
    public int OpenFlags { get; set; }
    public int FixedFlags { get; set; }
    public int DismissedFlags { get; set; }
    public decimal HoursAwaitingApproval { get; set; }
}
