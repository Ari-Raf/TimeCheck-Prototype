namespace TimeCheck.Tests;

/// <summary>
/// Rule 9, usp_FlagBlankComment: billable hours with no comment saying what
/// was done.
/// </summary>
[Collection("Rule tests")]
public class BlankCommentRuleTests
{
    private static readonly DateTime Tuesday = new(2026, 3, 10);

    private readonly RuleTestDatabase _database;

    public BlankCommentRuleTests(RuleTestDatabase database)
    {
        _database = database;
    }

    // A Theory runs the same test once for each InlineData line. The three
    // lines are the three ways a comment can be blank.
    [Theory]
    [InlineData(null)]    // never filled in
    [InlineData("")]      // filled in and cleared
    [InlineData("   ")]   // spaces only
    public async Task ABillableLineWithNoComment_IsFlagged(string? comment)
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        var entryId = await firm.AddEntryAsync(Tuesday, hours: 2, comment: comment);

        await firm.RunAsync("dbo.usp_FlagBlankComment");

        var flag = Assert.Single(await firm.GetFlagsAsync());
        Assert.Equal("BlankComment", flag.RuleCode);
        Assert.Equal(entryId, flag.EntryId);
        Assert.Equal("Medium", flag.Severity);
        Assert.Equal(200m, flag.DollarsAtRisk);   // 2 hours at $100 with nothing to back them up
    }

    [Fact]
    public async Task ALineWithAComment_IsNotFlagged()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        await firm.AddEntryAsync(Tuesday, hours: 2, comment: "Markup of grading plan");

        await firm.RunAsync("dbo.usp_FlagBlankComment");

        Assert.Empty(await firm.GetFlagsAsync());
    }

    [Fact]
    public async Task ABlankCommentOnAnOverheadLine_DoesNotMatter()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        var timeOffProjectId = await firm.AddProjectAsync("00-002", chargeType: "Overhead");
        var phaseId = await firm.AddPhaseAsync(timeOffProjectId, "01", budgetedHours: null);
        var taskId = await firm.AddTaskAsync(phaseId, "010");
        await firm.AddEntryAsync(Tuesday, hours: 8, comment: null,
                                 projectId: timeOffProjectId, phaseId: phaseId, taskId: taskId);

        await firm.RunAsync("dbo.usp_FlagBlankComment");

        // A vacation day never reaches an invoice.
        Assert.Empty(await firm.GetFlagsAsync());
    }
}
