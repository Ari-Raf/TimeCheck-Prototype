namespace TimeCheck.Tests;

/// <summary>
/// Rule 3, usp_FlagImpossibleDay: more than 16 hours recorded by one
/// employee on one day. The flag points at the day, not at a line.
/// </summary>
[Collection("Rule tests")]
public class ImpossibleDayRuleTests
{
    private static readonly DateTime Tuesday = new(2026, 3, 10);

    private readonly RuleTestDatabase _database;

    public ImpossibleDayRuleTests(RuleTestDatabase database)
    {
        _database = database;
    }

    [Fact]
    public async Task MoreThan16HoursInOneDay_RaisesOneFlagForTheDay()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        var otherTaskId = await firm.AddTaskAsync(firm.PhaseId, "020");
        await firm.AddEntryAsync(Tuesday, hours: 9);
        await firm.AddEntryAsync(Tuesday, hours: 8, taskId: otherTaskId);

        await firm.RunAsync("dbo.usp_FlagImpossibleDay");

        // Two lines, one flag: the day is what is wrong.
        var flag = Assert.Single(await firm.GetFlagsAsync());
        Assert.Equal("ImpossibleDay", flag.RuleCode);
        Assert.Null(flag.EntryId);
        Assert.Equal(firm.EmployeeId, flag.EmployeeId);
        Assert.Equal(Tuesday, flag.WorkDate);
        Assert.Equal("High", flag.Severity);
        Assert.Equal(1700m, flag.DollarsAtRisk);   // all 17 hours of the day at $100
    }

    [Fact]
    public async Task Exactly16Hours_IsAllowed()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        var otherTaskId = await firm.AddTaskAsync(firm.PhaseId, "020");
        await firm.AddEntryAsync(Tuesday, hours: 8);
        await firm.AddEntryAsync(Tuesday, hours: 8, taskId: otherTaskId);

        await firm.RunAsync("dbo.usp_FlagImpossibleDay");

        Assert.Empty(await firm.GetFlagsAsync());
    }

    [Fact]
    public async Task HoursOnDifferentDays_AreNotAddedTogether()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        await firm.AddEntryAsync(Tuesday, hours: 9);
        await firm.AddEntryAsync(Tuesday.AddDays(1), hours: 9);

        await firm.RunAsync("dbo.usp_FlagImpossibleDay");

        Assert.Empty(await firm.GetFlagsAsync());
    }

    [Fact]
    public async Task DraftHours_AreNotCounted()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        var otherTaskId = await firm.AddTaskAsync(firm.PhaseId, "020");
        await firm.AddEntryAsync(Tuesday, hours: 9);
        await firm.AddEntryAsync(Tuesday, hours: 8, status: "Draft", taskId: otherTaskId);

        await firm.RunAsync("dbo.usp_FlagImpossibleDay");

        // Only 9 hours have been submitted so far.
        Assert.Empty(await firm.GetFlagsAsync());
    }
}
