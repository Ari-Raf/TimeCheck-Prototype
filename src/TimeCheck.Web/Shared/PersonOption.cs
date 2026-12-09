namespace TimeCheck.Web.Shared;

/// <summary>One choice in the employee picker or the project manager picker.</summary>
public class PersonOption
{
    public int EmployeeId { get; set; }
    public string Name { get; set; } = "";
    public string Title { get; set; } = "";
}
