namespace TimeCheck.Tests;

/// <summary>
/// usp_RunAllRules: the one procedure the site calls. It clears the open
/// flags, runs every rule, and respects a project manager's earlier decisions.
/// </summary>
[Collection("Rule tests")]
public class RunAllRulesTests
{
    private static readonly DateTime Tuesday = new(2026, 3, 10);

    private readonly RuleTestDatabase _database;

    public RunAllRulesTests(RuleTestDatabase database)
    {
        _database = database;
    }

    [Fact]
    public async Task AnOrdinaryLine_PassesAllNineRules()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        await firm.AddEntryAsync(Tuesday, hours: 3);

        await firm.RunAsync("dbo.usp_RunAllRules");

        // Assigned project, right labor code, a comment, entered the same
        // day, open phase, inside the budget: nothing to flag.
        Assert.Empty(await firm.GetFlagsAsync());
    }

    [Fact]
    public async Task RunningTheAuditTwice_DoesNotDoubleTheFlags()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        await firm.AddEntryAsync(Tuesday, hours: 3);
        await firm.AddEntryAsync(Tuesday, hours: 3);

        await firm.RunAsync("dbo.usp_RunAllRules");
        await firm.RunAsync("dbo.usp_RunAllRules");

        Assert.Single(await firm.GetFlagsAsync());
    }

    [Fact]
    public async Task ADismissedFlag_IsNotRaisedAgain()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        await firm.AddEntryAsync(Tuesday, hours: 3);
        await firm.AddEntryAsync(Tuesday, hours: 3);
        await firm.RunAsync("dbo.usp_RunAllRules");
        var firstFlag = Assert.Single(await firm.GetFlagsAsync());

        await firm.DismissFlagAsync(firstFlag.FlagId);
        await firm.RunAsync("dbo.usp_RunAllRules");

        // Still exactly one flag, and it is the dismissed one: the project
        // manager said these hours are fine, so the audit does not ask again.
        var flag = Assert.Single(await firm.GetFlagsAsync());
        Assert.Equal("Dismissed", flag.Status);
    }

    [Fact]
    public async Task OneLineCanBreakTwoRules_AndGetsAFlagFromEach()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        var closedOn = new DateTime(2026, 3, 6);
        var closedPhaseId = await firm.AddPhaseAsync(firm.ProjectId, "02", budgetedHours: 100, closedDate: closedOn);
        var taskId = await firm.AddTaskAsync(closedPhaseId, "010");
        await firm.AddEntryAsync(Tuesday, hours: 3, phaseId: closedPhaseId, taskId: taskId);                 // after the phase closed
        var copyId = await firm.AddEntryAsync(Tuesday, hours: 3, phaseId: closedPhaseId, taskId: taskId);    // ...and entered twice

        await firm.RunAsync("dbo.usp_RunAllRules");

        var rulesOnTheCopy = (await firm.GetFlagsAsync())
            .Where(flag => flag.EntryId == copyId)
            .Select(flag => flag.RuleCode)
            .OrderBy(ruleCode => ruleCode)
            .ToList();

        Assert.Equal(new[] { "ClosedPhase", "Duplicate" }, rulesOnTheCopy);
    }
}
