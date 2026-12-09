namespace TimeCheck.Tests;

/// <summary>
/// Rule 8, usp_FlagOutOfPattern: an employee billing time to a client
/// project they are not assigned to.
/// </summary>
[Collection("Rule tests")]
public class OutOfPatternRuleTests
{
    private static readonly DateTime Tuesday = new(2026, 3, 10);

    private readonly RuleTestDatabase _database;

    public OutOfPatternRuleTests(RuleTestDatabase database)
    {
        _database = database;
    }

    [Fact]
    public async Task ALineOnAProjectTheEmployeeIsNotAssignedTo_IsFlagged()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        var projectId = await firm.AddProjectAsync("99-002", assignEmployee: false);
        var phaseId = await firm.AddPhaseAsync(projectId, "01", budgetedHours: 100);
        var taskId = await firm.AddTaskAsync(phaseId, "010");
        var entryId = await firm.AddEntryAsync(Tuesday, hours: 2, projectId: projectId, phaseId: phaseId, taskId: taskId);

        await firm.RunAsync("dbo.usp_FlagOutOfPattern");

        var flag = Assert.Single(await firm.GetFlagsAsync());
        Assert.Equal("OutOfPattern", flag.RuleCode);
        Assert.Equal(entryId, flag.EntryId);
        Assert.Equal("Medium", flag.Severity);
        Assert.Equal(200m, flag.DollarsAtRisk);   // 2 hours at $100 on the wrong client's invoice
        Assert.Contains("99-002", flag.Reason);
    }

    [Fact]
    public async Task ALineOnAnAssignedProject_IsNotFlagged()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        await firm.AddEntryAsync(Tuesday, hours: 2);

        await firm.RunAsync("dbo.usp_FlagOutOfPattern");

        Assert.Empty(await firm.GetFlagsAsync());
    }

    [Fact]
    public async Task OverheadProjects_AreNeverFlagged_BecauseNobodyIsAssignedToThem()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        var officeProjectId = await firm.AddProjectAsync("00-001", chargeType: "Overhead");
        var phaseId = await firm.AddPhaseAsync(officeProjectId, "01", budgetedHours: null);
        var taskId = await firm.AddTaskAsync(phaseId, "010");
        await firm.AddEntryAsync(Tuesday, hours: 2, projectId: officeProjectId, phaseId: phaseId, taskId: taskId);

        await firm.RunAsync("dbo.usp_FlagOutOfPattern");

        Assert.Empty(await firm.GetFlagsAsync());
    }
}
