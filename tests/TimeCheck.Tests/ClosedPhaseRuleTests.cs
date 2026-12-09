namespace TimeCheck.Tests;

/// <summary>
/// Rule 1, usp_FlagClosedPhase: hours dated after a phase (or its whole
/// project) was closed.
/// </summary>
[Collection("Rule tests")]
public class ClosedPhaseRuleTests
{
    private static readonly DateTime ClosedOn = new(2026, 3, 13);

    private readonly RuleTestDatabase _database;

    public ClosedPhaseRuleTests(RuleTestDatabase database)
    {
        _database = database;
    }

    [Fact]
    public async Task HoursDatedAfterThePhaseClosed_AreFlaggedForTheirFullBillingValue()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        var closedPhaseId = await firm.AddPhaseAsync(firm.ProjectId, "02", budgetedHours: 100, closedDate: ClosedOn);
        var taskId = await firm.AddTaskAsync(closedPhaseId, "010");
        var lateEntryId = await firm.AddEntryAsync(ClosedOn.AddDays(3), hours: 2, phaseId: closedPhaseId, taskId: taskId);

        await firm.RunAsync("dbo.usp_FlagClosedPhase");

        var flag = Assert.Single(await firm.GetFlagsAsync());
        Assert.Equal("ClosedPhase", flag.RuleCode);
        Assert.Equal(lateEntryId, flag.EntryId);
        Assert.Equal("High", flag.Severity);
        Assert.Equal(200m, flag.DollarsAtRisk);   // 2 hours at $100
        Assert.Contains("closed on Mar 13, 2026", flag.Reason);
    }

    [Fact]
    public async Task HoursDatedOnOrBeforeTheClosingDate_AreNotFlagged()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        var closedPhaseId = await firm.AddPhaseAsync(firm.ProjectId, "02", budgetedHours: 100, closedDate: ClosedOn);
        var taskId = await firm.AddTaskAsync(closedPhaseId, "010");
        await firm.AddEntryAsync(ClosedOn.AddDays(-1), hours: 2, phaseId: closedPhaseId, taskId: taskId);
        await firm.AddEntryAsync(ClosedOn, hours: 2, phaseId: closedPhaseId, taskId: taskId);   // the last allowed day

        await firm.RunAsync("dbo.usp_FlagClosedPhase");

        Assert.Empty(await firm.GetFlagsAsync());
    }

    [Fact]
    public async Task HoursOnAnOpenPhaseOfAClosedProject_AreFlagged()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        var closedProjectId = await firm.AddProjectAsync("99-002", closedDate: ClosedOn);
        var openPhaseId = await firm.AddPhaseAsync(closedProjectId, "01", budgetedHours: 100);
        var taskId = await firm.AddTaskAsync(openPhaseId, "010");
        await firm.AddEntryAsync(ClosedOn.AddDays(5), hours: 1.5m, projectId: closedProjectId, phaseId: openPhaseId, taskId: taskId);

        await firm.RunAsync("dbo.usp_FlagClosedPhase");

        var flag = Assert.Single(await firm.GetFlagsAsync());
        Assert.StartsWith("Project 99-002 closed on", flag.Reason);
        Assert.Equal(150m, flag.DollarsAtRisk);
    }

    [Fact]
    public async Task DraftHours_AreNotAuditedYet()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        var closedPhaseId = await firm.AddPhaseAsync(firm.ProjectId, "02", budgetedHours: 100, closedDate: ClosedOn);
        var taskId = await firm.AddTaskAsync(closedPhaseId, "010");
        await firm.AddEntryAsync(ClosedOn.AddDays(3), hours: 2, status: "Draft", phaseId: closedPhaseId, taskId: taskId);

        await firm.RunAsync("dbo.usp_FlagClosedPhase");

        Assert.Empty(await firm.GetFlagsAsync());
    }
}
