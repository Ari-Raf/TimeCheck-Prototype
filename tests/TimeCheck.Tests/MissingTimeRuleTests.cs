namespace TimeCheck.Tests;

/// <summary>
/// Rule 4, usp_FlagMissingTime: a working day on which an employee has no
/// hours and no absence. A working day is a Monday to Friday on which
/// somebody at the firm has submitted time.
///
/// Each test has two people. The firm's own employee works the day, which
/// makes it a working day. The second employee is the one being checked.
/// </summary>
[Collection("Rule tests")]
public class MissingTimeRuleTests
{
    private static readonly DateTime Tuesday = new(2026, 3, 10);
    private static readonly DateTime Saturday = new(2026, 3, 14);

    private readonly RuleTestDatabase _database;

    public MissingTimeRuleTests(RuleTestDatabase database)
    {
        _database = database;
    }

    [Fact]
    public async Task AnEmployeeWithNothingRecorded_OnADayOthersWorked_IsFlagged()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        var secondEmployeeId = await firm.AddEmployeeAsync("9002");
        await firm.AddEntryAsync(Tuesday, hours: 8);

        await firm.RunAsync("dbo.usp_FlagMissingTime");

        var flag = Assert.Single(await firm.GetFlagsAsync());
        Assert.Equal("MissingTime", flag.RuleCode);
        Assert.Null(flag.EntryId);
        Assert.Equal(secondEmployeeId, flag.EmployeeId);
        Assert.Equal(Tuesday, flag.WorkDate);
        Assert.Equal("Medium", flag.Severity);
        Assert.Equal(0m, flag.DollarsAtRisk);   // nothing was billed, so nothing can be priced
    }

    [Fact]
    public async Task ADraftLine_MeansTheTimesheetHasBeenStarted_SoItIsNotMissing()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        var secondEmployeeId = await firm.AddEmployeeAsync("9002");
        await firm.AddEntryAsync(Tuesday, hours: 8);
        await firm.AddEntryAsync(Tuesday, hours: 8, status: "Draft", employeeId: secondEmployeeId);

        await firm.RunAsync("dbo.usp_FlagMissingTime");

        Assert.Empty(await firm.GetFlagsAsync());
    }

    [Fact]
    public async Task ADayOff_RecordedOnAnOverheadProject_IsNotMissing()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        var secondEmployeeId = await firm.AddEmployeeAsync("9002");
        var timeOffProjectId = await firm.AddProjectAsync("00-002", chargeType: "Overhead");
        var timeOffPhaseId = await firm.AddPhaseAsync(timeOffProjectId, "01", budgetedHours: null);
        var vacationTaskId = await firm.AddTaskAsync(timeOffPhaseId, "010");
        await firm.AddEntryAsync(Tuesday, hours: 8);
        await firm.AddEntryAsync(Tuesday, hours: 8, employeeId: secondEmployeeId,
                                 projectId: timeOffProjectId, phaseId: timeOffPhaseId, taskId: vacationTaskId);

        await firm.RunAsync("dbo.usp_FlagMissingTime");

        Assert.Empty(await firm.GetFlagsAsync());
    }

    [Fact]
    public async Task AWeekend_IsNotAWorkingDay_EvenIfSomeoneWorkedIt()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        await firm.AddEmployeeAsync("9002");
        await firm.AddEntryAsync(Saturday, hours: 4);

        await firm.RunAsync("dbo.usp_FlagMissingTime");

        Assert.Empty(await firm.GetFlagsAsync());
    }

    [Fact]
    public async Task ADayWithOnlyDraftTime_IsNotAWorkingDayYet()
    {
        var firm = await TestFirm.CreateAsync(_database.Db);
        await firm.AddEmployeeAsync("9002");
        await firm.AddEntryAsync(Tuesday, hours: 8, status: "Draft");

        await firm.RunAsync("dbo.usp_FlagMissingTime");

        // Nobody has submitted anything for Tuesday, so nobody is late yet.
        Assert.Empty(await firm.GetFlagsAsync());
    }
}
