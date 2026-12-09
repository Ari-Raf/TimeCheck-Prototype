namespace TimeCheck.Tests;

/// <summary>
/// Rule 2, usp_FlagOverBudget: lines that take a phase past its budgeted
/// hours. The test firm's phase has a budget of 20 hours.
/// </summary>
[Collection("Rule tests")]
public class OverBudgetRuleTests
{
    private static readonly DateTime Monday = new(2026, 3, 9);

    private readonly RuleTestDatabase _database;

    public OverBudgetRuleTests(RuleTestDatabase database)
    {
        _database = database;
    }

    [Fact]
    public async Task TheLineThatCrossesTheBudget_IsFlaggedForOnlyTheHoursPastIt()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        await firm.AddEntryAsync(Monday, hours: 8);                                       // total  8
        await firm.AddEntryAsync(Monday.AddDays(1), hours: 8);                            // total 16
        var crossingEntryId = await firm.AddEntryAsync(Monday.AddDays(2), hours: 8);      // total 24: 4 hours over

        await firm.RunAsync("dbo.usp_FlagOverBudget");

        var flag = Assert.Single(await firm.GetFlagsAsync());
        Assert.Equal("OverBudget", flag.RuleCode);
        Assert.Equal(crossingEntryId, flag.EntryId);
        Assert.Equal(firm.PhaseId, flag.PhaseId);
        Assert.Equal("Medium", flag.Severity);
        Assert.Equal(400m, flag.DollarsAtRisk);   // 4 hours at $100, not all 8
    }

    [Fact]
    public async Task LinesAfterTheBudgetIsGone_AreFlaggedForAllTheirHours()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        await firm.AddEntryAsync(Monday, hours: 12);
        await firm.AddEntryAsync(Monday.AddDays(1), hours: 12);                       // total 24: 4 hours over
        var laterEntryId = await firm.AddEntryAsync(Monday.AddDays(2), hours: 3);     // already over: all 3 hours

        await firm.RunAsync("dbo.usp_FlagOverBudget");

        var flags = await firm.GetFlagsAsync();
        Assert.Equal(2, flags.Count);
        Assert.Equal(300m, flags.Single(flag => flag.EntryId == laterEntryId).DollarsAtRisk);
    }

    [Fact]
    public async Task APhaseExactlyAtItsBudget_IsNotFlagged()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        await firm.AddEntryAsync(Monday, hours: 12);
        await firm.AddEntryAsync(Monday.AddDays(1), hours: 8);   // total 20, the whole budget and no more

        await firm.RunAsync("dbo.usp_FlagOverBudget");

        Assert.Empty(await firm.GetFlagsAsync());
    }

    [Fact]
    public async Task APhaseWithNoBudget_IsNeverFlagged()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        var noBudgetPhaseId = await firm.AddPhaseAsync(firm.ProjectId, "02", budgetedHours: null);
        var taskId = await firm.AddTaskAsync(noBudgetPhaseId, "010");
        await firm.AddEntryAsync(Monday, hours: 24, phaseId: noBudgetPhaseId, taskId: taskId);
        await firm.AddEntryAsync(Monday.AddDays(1), hours: 24, phaseId: noBudgetPhaseId, taskId: taskId);

        await firm.RunAsync("dbo.usp_FlagOverBudget");

        Assert.Empty(await firm.GetFlagsAsync());
    }

    [Fact]
    public async Task OverheadProjects_AreNotFlagged()
    {
        // Overhead time (office, vacation) is never invoiced, so going past
        // a budget there puts no billing at risk.
        var firm = await TestFirm.CreateAsync(_database.Db);
        var overheadProjectId = await firm.AddProjectAsync("00-900", chargeType: "Overhead");
        var phaseId = await firm.AddPhaseAsync(overheadProjectId, "01", budgetedHours: 5);
        var taskId = await firm.AddTaskAsync(phaseId, "010");
        await firm.AddEntryAsync(Monday, hours: 8, projectId: overheadProjectId, phaseId: phaseId, taskId: taskId);

        await firm.RunAsync("dbo.usp_FlagOverBudget");

        Assert.Empty(await firm.GetFlagsAsync());
    }
}
