namespace TimeCheck.Tests;

/// <summary>
/// Rule 7, usp_FlagRateMismatch: a line charged under a labor code that is
/// different from the one the employee is assigned under on that project.
///
/// The firm's employee is assigned to the firm's project as ENG at $100.
/// The tests add a second code, SEN, at $150.
/// </summary>
[Collection("Rule tests")]
public class RateMismatchRuleTests
{
    private static readonly DateTime Tuesday = new(2026, 3, 10);

    private readonly RuleTestDatabase _database;

    public RateMismatchRuleTests(RuleTestDatabase database)
    {
        _database = database;
    }

    [Fact]
    public async Task ALineChargedUnderADifferentCodeThanTheAssignment_IsFlagged()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        var seniorCodeId = await firm.AddLaborCodeAsync("SEN", hourlyRate: 150);
        var entryId = await firm.AddEntryAsync(Tuesday, hours: 2, laborCodeId: seniorCodeId);

        await firm.RunAsync("dbo.usp_FlagRateMismatch");

        var flag = Assert.Single(await firm.GetFlagsAsync());
        Assert.Equal("RateMismatch", flag.RuleCode);
        Assert.Equal(entryId, flag.EntryId);
        Assert.Equal("High", flag.Severity);
        Assert.Equal(100m, flag.DollarsAtRisk);   // 2 hours x ($150 charged - $100 assigned)
        Assert.Contains("SEN", flag.Reason);
        Assert.Contains("ENG", flag.Reason);
    }

    [Fact]
    public async Task ALineBilledTooLow_IsFlaggedWithAPositiveAmount()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        var seniorCodeId = await firm.AddLaborCodeAsync("SEN", hourlyRate: 150);
        var (projectId, phaseId, taskId) = await AddProjectAssignedAsAsync(firm, seniorCodeId);
        await firm.AddEntryAsync(Tuesday, hours: 2, projectId: projectId, phaseId: phaseId, taskId: taskId);   // charged as ENG

        await firm.RunAsync("dbo.usp_FlagRateMismatch");

        var flag = Assert.Single(await firm.GetFlagsAsync());
        Assert.Equal(100m, flag.DollarsAtRisk);   // $100 under-billed, shown without a minus sign
    }

    [Fact]
    public async Task TheAssignmentDecides_NotTheEmployeesUsualCode()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        var seniorCodeId = await firm.AddLaborCodeAsync("SEN", hourlyRate: 150);
        var (projectId, phaseId, taskId) = await AddProjectAssignedAsAsync(firm, seniorCodeId);
        await firm.AddEntryAsync(Tuesday, hours: 2, projectId: projectId, phaseId: phaseId, taskId: taskId,
                                 laborCodeId: seniorCodeId);

        await firm.RunAsync("dbo.usp_FlagRateMismatch");

        // The employee is usually ENG, but on this project they are assigned
        // as SEN and charged as SEN. That is correct.
        Assert.Empty(await firm.GetFlagsAsync());
    }

    [Fact]
    public async Task ALineOnAProjectWithNoAssignment_IsLeftToTheOutOfPatternRule()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        var seniorCodeId = await firm.AddLaborCodeAsync("SEN", hourlyRate: 150);
        var projectId = await firm.AddProjectAsync("99-002", assignEmployee: false);
        var phaseId = await firm.AddPhaseAsync(projectId, "01", budgetedHours: 100);
        var taskId = await firm.AddTaskAsync(phaseId, "010");
        await firm.AddEntryAsync(Tuesday, hours: 2, projectId: projectId, phaseId: phaseId, taskId: taskId,
                                 laborCodeId: seniorCodeId);

        await firm.RunAsync("dbo.usp_FlagRateMismatch");

        Assert.Empty(await firm.GetFlagsAsync());
    }

    /// <summary>A second client project on which the firm's employee is assigned under the given labor code.</summary>
    private static async Task<(int ProjectId, int PhaseId, int TaskId)> AddProjectAssignedAsAsync(TestFirm firm, int laborCodeId)
    {
        var projectId = await firm.AddProjectAsync("99-002", assignEmployee: false);
        await firm.AssignAsync(firm.EmployeeId, projectId, laborCodeId);
        var phaseId = await firm.AddPhaseAsync(projectId, "01", budgetedHours: 100);
        var taskId = await firm.AddTaskAsync(phaseId, "010");
        return (projectId, phaseId, taskId);
    }
}
