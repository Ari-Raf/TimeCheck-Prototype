namespace TimeCheck.Tests;

/// <summary>
/// Rule 6, usp_FlagLateEntry: a line entered more than 7 days after the day
/// the work was done.
/// </summary>
[Collection("Rule tests")]
public class LateEntryRuleTests
{
    private static readonly DateTime Tuesday = new(2026, 3, 10);

    private readonly RuleTestDatabase _database;

    public LateEntryRuleTests(RuleTestDatabase database)
    {
        _database = database;
    }

    [Fact]
    public async Task ALineEnteredEightDaysLater_IsFlagged()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        var lateEntryId = await firm.AddEntryAsync(Tuesday, hours: 2, enteredAt: Tuesday.AddDays(8).AddHours(9));

        await firm.RunAsync("dbo.usp_FlagLateEntry");

        var flag = Assert.Single(await firm.GetFlagsAsync());
        Assert.Equal("LateEntry", flag.RuleCode);
        Assert.Equal(lateEntryId, flag.EntryId);
        Assert.Equal("Medium", flag.Severity);
        Assert.Equal(200m, flag.DollarsAtRisk);   // 2 hours at $100
        Assert.Contains("8 days", flag.Reason);
    }

    [Fact]
    public async Task ALineEnteredExactlySevenDaysLater_IsAllowed_HoweverLateInTheDay()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        await firm.AddEntryAsync(Tuesday, hours: 2, enteredAt: Tuesday.AddDays(7).AddHours(23));

        await firm.RunAsync("dbo.usp_FlagLateEntry");

        // Whole days are counted. 11 pm on the seventh day is still 7 days.
        Assert.Empty(await firm.GetFlagsAsync());
    }

    [Fact]
    public async Task ALineEnteredTheSameDay_IsNotFlagged()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        await firm.AddEntryAsync(Tuesday, hours: 2, enteredAt: Tuesday.AddHours(17));

        await firm.RunAsync("dbo.usp_FlagLateEntry");

        Assert.Empty(await firm.GetFlagsAsync());
    }

    [Fact]
    public async Task ALateLineStillInDraft_IsNotFlagged()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        await firm.AddEntryAsync(Tuesday, hours: 2, status: "Draft", enteredAt: Tuesday.AddDays(20));

        await firm.RunAsync("dbo.usp_FlagLateEntry");

        Assert.Empty(await firm.GetFlagsAsync());
    }
}
