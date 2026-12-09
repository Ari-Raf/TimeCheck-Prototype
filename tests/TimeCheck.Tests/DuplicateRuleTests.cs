namespace TimeCheck.Tests;

/// <summary>
/// Rule 5, usp_FlagDuplicate: the same employee, project, phase, task, date
/// and hours entered more than once.
/// </summary>
[Collection("Rule tests")]
public class DuplicateRuleTests
{
    private static readonly DateTime Tuesday = new(2026, 3, 10);

    private readonly RuleTestDatabase _database;

    public DuplicateRuleTests(RuleTestDatabase database)
    {
        _database = database;
    }

    [Fact]
    public async Task TheSecondCopyOfALine_IsFlagged_AndTheFirstIsNot()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        await firm.AddEntryAsync(Tuesday, hours: 3);
        var secondCopyId = await firm.AddEntryAsync(Tuesday, hours: 3);

        await firm.RunAsync("dbo.usp_FlagDuplicate");

        var flag = Assert.Single(await firm.GetFlagsAsync());
        Assert.Equal("Duplicate", flag.RuleCode);
        Assert.Equal(secondCopyId, flag.EntryId);
        Assert.Equal("High", flag.Severity);
        Assert.Equal(300m, flag.DollarsAtRisk);   // 3 hours at $100 would be billed twice
    }

    [Fact]
    public async Task ThreeCopies_RaiseTwoFlags()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        await firm.AddEntryAsync(Tuesday, hours: 3);
        await firm.AddEntryAsync(Tuesday, hours: 3);
        await firm.AddEntryAsync(Tuesday, hours: 3);

        await firm.RunAsync("dbo.usp_FlagDuplicate");

        Assert.Equal(2, (await firm.GetFlagsAsync()).Count);
    }

    [Fact]
    public async Task LinesThatDifferInHoursDateOrTask_AreNotDuplicates()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        var otherTaskId = await firm.AddTaskAsync(firm.PhaseId, "020");
        await firm.AddEntryAsync(Tuesday, hours: 3);
        await firm.AddEntryAsync(Tuesday, hours: 2);                        // different hours
        await firm.AddEntryAsync(Tuesday.AddDays(1), hours: 3);             // different day
        await firm.AddEntryAsync(Tuesday, hours: 3, taskId: otherTaskId);   // different task

        await firm.RunAsync("dbo.usp_FlagDuplicate");

        Assert.Empty(await firm.GetFlagsAsync());
    }
}
