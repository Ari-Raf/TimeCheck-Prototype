using System.Data;
using Dapper;
using TimeCheck.Web.Data;

namespace TimeCheck.Tests;

/// <summary>
/// The smallest firm a rule can be tested on: one labor code billed at
/// $100 an hour, one employee, one client project with one open phase
/// (budget 20 hours) and one task. The employee is assigned to the project
/// under that labor code, so an ordinary line breaks no rule.
///
/// Round numbers are deliberate. With a $100 rate the expected dollars in a
/// test can be worked out in your head: 2 hours is $200.
/// </summary>
public class TestFirm
{
    public const decimal HourlyRate = 100m;
    public const decimal PhaseBudgetHours = 20m;

    private readonly DbConnectionFactory _db;

    private TestFirm(DbConnectionFactory db)
    {
        _db = db;
    }

    public int LaborCodeId { get; private set; }
    public int EmployeeId { get; private set; }
    public int ProjectId { get; private set; }
    public int PhaseId { get; private set; }
    public int TaskId { get; private set; }

    /// <summary>Empties every table, then adds the one-of-everything firm described above.</summary>
    public static async Task<TestFirm> CreateAsync(DbConnectionFactory db)
    {
        var firm = new TestFirm(db);

        using var connection = db.Create();

        // Children before parents, so no foreign key is left pointing at nothing.
        await connection.ExecuteAsync("""
            DELETE FROM dbo.SeededErrors;
            DELETE FROM dbo.Flags;
            DELETE FROM dbo.TimesheetEntries;
            DELETE FROM dbo.CalendarEvents;
            DELETE FROM dbo.ProjectAssignments;
            DELETE FROM dbo.Tasks;
            DELETE FROM dbo.Phases;
            DELETE FROM dbo.Projects;
            DELETE FROM dbo.BillingRates;
            DELETE FROM dbo.Employees;
            DELETE FROM dbo.LaborCodes;
            """);

        firm.LaborCodeId = await connection.QuerySingleAsync<int>("""
            INSERT INTO dbo.LaborCodes (Code, Description) VALUES ('ENG', 'Engineer');
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """);

        await connection.ExecuteAsync(
            "INSERT INTO dbo.BillingRates (LaborCodeId, HourlyRate, EffectiveFrom) VALUES (@LaborCodeId, @HourlyRate, '2020-01-01');",
            new { firm.LaborCodeId, HourlyRate });

        firm.EmployeeId = await connection.QuerySingleAsync<int>("""
            INSERT INTO dbo.Employees (EmployeeNumber, FirstName, LastName, Title, DefaultLaborCodeId)
            VALUES ('9001', 'Test', 'Employee', 'Engineer', @LaborCodeId);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """, new { firm.LaborCodeId });

        firm.ProjectId = await firm.AddProjectAsync("99-001");
        firm.PhaseId = await firm.AddPhaseAsync(firm.ProjectId, "01", PhaseBudgetHours);
        firm.TaskId = await firm.AddTaskAsync(firm.PhaseId, "010");

        return firm;
    }

    /// <summary>
    /// Adds a project. Give a closed date to make it a closed project. The
    /// firm's employee is assigned to a client project unless assignEmployee
    /// is false. Overhead projects ("Overhead") never have assignments.
    /// </summary>
    public async Task<int> AddProjectAsync(string projectNumber, string chargeType = "Regular", DateTime? closedDate = null,
                                           bool assignEmployee = true)
    {
        const string sql = """
            INSERT INTO dbo.Projects (ProjectNumber, ProjectName, ClientName, ProjectManagerId, ChargeType, Status, ClosedDate)
            VALUES (@ProjectNumber, 'Test Project', 'Test Client', @EmployeeId, @ChargeType, @Status, @ClosedDate);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        int projectId;
        using (var connection = _db.Create())
        {
            projectId = await connection.QuerySingleAsync<int>(sql, new
            {
                ProjectNumber = projectNumber,
                EmployeeId,
                ChargeType = chargeType,
                Status = closedDate == null ? "Open" : "Closed",
                ClosedDate = closedDate
            });
        }

        if (assignEmployee && chargeType == "Regular")
        {
            await AssignAsync(EmployeeId, projectId, LaborCodeId);
        }

        return projectId;
    }

    /// <summary>Assigns an employee to a project under a labor code.</summary>
    public async Task AssignAsync(int employeeId, int projectId, int laborCodeId)
    {
        const string sql = """
            INSERT INTO dbo.ProjectAssignments (ProjectId, EmployeeId, LaborCodeId)
            VALUES (@ProjectId, @EmployeeId, @LaborCodeId);
            """;

        using var connection = _db.Create();
        await connection.ExecuteAsync(sql, new { ProjectId = projectId, EmployeeId = employeeId, LaborCodeId = laborCodeId });
    }

    /// <summary>Adds a second labor code with its own billing rate, e.g. ("SEN", 150).</summary>
    public async Task<int> AddLaborCodeAsync(string code, decimal hourlyRate)
    {
        const string sql = """
            INSERT INTO dbo.LaborCodes (Code, Description) VALUES (@Code, @Code);
            DECLARE @LaborCodeId INT = CAST(SCOPE_IDENTITY() AS INT);
            INSERT INTO dbo.BillingRates (LaborCodeId, HourlyRate, EffectiveFrom) VALUES (@LaborCodeId, @HourlyRate, '2020-01-01');
            SELECT @LaborCodeId;
            """;

        using var connection = _db.Create();
        return await connection.QuerySingleAsync<int>(sql, new { Code = code, HourlyRate = hourlyRate });
    }

    /// <summary>Adds another employee. They are not assigned to any project.</summary>
    public async Task<int> AddEmployeeAsync(string employeeNumber)
    {
        const string sql = """
            INSERT INTO dbo.Employees (EmployeeNumber, FirstName, LastName, Title, DefaultLaborCodeId)
            VALUES (@EmployeeNumber, 'Second', 'Employee', 'Engineer', @LaborCodeId);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        using var connection = _db.Create();
        return await connection.QuerySingleAsync<int>(sql, new { EmployeeNumber = employeeNumber, LaborCodeId });
    }

    /// <summary>Adds a phase. Give a closed date to make it a closed phase; pass null hours for a phase with no budget.</summary>
    public async Task<int> AddPhaseAsync(int projectId, string phaseCode, decimal? budgetedHours, DateTime? closedDate = null)
    {
        const string sql = """
            INSERT INTO dbo.Phases (ProjectId, PhaseCode, PhaseName, BudgetedHours, BudgetedFee, Status, ClosedDate)
            VALUES (@ProjectId, @PhaseCode, 'Test Phase', @BudgetedHours, @BudgetedFee, @Status, @ClosedDate);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        using var connection = _db.Create();
        return await connection.QuerySingleAsync<int>(sql, new
        {
            ProjectId = projectId,
            PhaseCode = phaseCode,
            BudgetedHours = budgetedHours,
            BudgetedFee = budgetedHours * HourlyRate,
            Status = closedDate == null ? "Open" : "Closed",
            ClosedDate = closedDate
        });
    }

    public async Task<int> AddTaskAsync(int phaseId, string taskCode)
    {
        const string sql = """
            INSERT INTO dbo.Tasks (PhaseId, TaskCode, TaskName) VALUES (@PhaseId, @TaskCode, 'Test Task');
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        using var connection = _db.Create();
        return await connection.QuerySingleAsync<int>(sql, new { PhaseId = phaseId, TaskCode = taskCode });
    }

    /// <summary>
    /// Adds a timesheet line and returns its EntryId. With only a date and
    /// hours it goes on the firm's one project, phase and task; name a
    /// different project, phase or task to put it somewhere else.
    ///
    /// The rest are for the rules that look at them: the comment, when the
    /// line was entered (the work date itself unless given), the labor code
    /// it was charged under, and whose line it is.
    /// </summary>
    public async Task<int> AddEntryAsync(DateTime workDate, decimal hours, string status = "Approved",
                                         int? projectId = null, int? phaseId = null, int? taskId = null,
                                         string? comment = "Design work", DateTime? enteredAt = null,
                                         int? laborCodeId = null, int? employeeId = null)
    {
        const string sql = """
            INSERT INTO dbo.TimesheetEntries
                (EmployeeId, ProjectId, PhaseId, TaskId, LaborCodeId, WorkDate, Hours, Comment, EnteredAt, Source, Status)
            VALUES
                (@EmployeeId, @ProjectId, @PhaseId, @TaskId, @LaborCodeId, @WorkDate, @Hours, @Comment, @EnteredAt, 'Manual', @Status);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        using var connection = _db.Create();
        return await connection.QuerySingleAsync<int>(sql, new
        {
            EmployeeId = employeeId ?? EmployeeId,
            ProjectId = projectId ?? ProjectId,
            PhaseId = phaseId ?? PhaseId,
            TaskId = taskId ?? TaskId,
            LaborCodeId = laborCodeId ?? LaborCodeId,
            WorkDate = workDate,
            Hours = hours,
            Comment = comment,
            EnteredAt = enteredAt ?? workDate,
            Status = status
        });
    }

    /// <summary>Runs one stored procedure, e.g. "dbo.usp_FlagDuplicate".</summary>
    public async Task RunAsync(string procedureName)
    {
        using var connection = _db.Create();
        await connection.ExecuteAsync(procedureName, commandType: CommandType.StoredProcedure);
    }

    /// <summary>Every flag in the table, oldest first.</summary>
    public async Task<List<FlagRecord>> GetFlagsAsync()
    {
        const string sql = """
            SELECT FlagId, RuleCode, EntryId, PhaseId, EmployeeId, WorkDate, Severity, Reason, DollarsAtRisk, Status
            FROM dbo.Flags
            ORDER BY FlagId;
            """;

        using var connection = _db.Create();
        return (await connection.QueryAsync<FlagRecord>(sql)).ToList();
    }

    public async Task DismissFlagAsync(int flagId)
    {
        using var connection = _db.Create();
        await connection.ExecuteAsync("UPDATE dbo.Flags SET Status = 'Dismissed' WHERE FlagId = @FlagId;", new { FlagId = flagId });
    }
}

/// <summary>One row of the Flags table, as the tests read it back.</summary>
public class FlagRecord
{
    public int FlagId { get; set; }
    public string RuleCode { get; set; } = "";
    public int? EntryId { get; set; }
    public int? PhaseId { get; set; }
    public int? EmployeeId { get; set; }    // filled in for whole-day flags only
    public DateTime? WorkDate { get; set; } // filled in for whole-day flags only
    public string Severity { get; set; } = "";
    public string Reason { get; set; } = "";
    public decimal DollarsAtRisk { get; set; }
    public string Status { get; set; } = "";
}
