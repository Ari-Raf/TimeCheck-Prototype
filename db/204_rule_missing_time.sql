/*
    204_rule_missing_time.sql
    Rule 4 of 9: MissingTime

    WHAT IT CHECKS
        A working day on which an employee has no hours at all: no project
        time and no absence.

    WHY IT MATTERS TO AN INVOICE
        A day with no timesheet is a day of work nobody is going to bill.
        The hours usually turn up weeks later from memory (see LateEntry),
        after the invoice for that period has already gone out.

    READS
        TimesheetEntries and Employees.

    WHAT COUNTS AS A WORKING DAY
        There is no calendar table, so the timesheets themselves are used: a
        working day is any Monday to Friday on which at least one person at
        the firm has Submitted or Approved time. On a statutory holiday
        everyone has a 'Statutory Holiday' line, so holidays take care of
        themselves.

    WHAT COUNTS AS "NO HOURS"
        The employee has no timesheet line at all that day: any project
        (Overhead included, because vacation and sick days are recorded on
        the Time Off project) and any status (a Draft line means they have
        started their timesheet, so it is not missing).

    WRITES
        One row in Flags per employee per missing day. There is no timesheet
        line to point at, so the flag points at the day:
            RuleCode       'MissingTime'
            EntryId        left out (NULL)
            EmployeeId     the employee
            WorkDate       the missing day
            Severity       'Medium'
            Reason         the employee and the day
            DollarsAtRisk  0 (nothing has been billed; the risk is hours
                           that never get billed, which cannot be priced)

    EDGE CASES
        - This is the only rule that looks for something that is NOT there,
          so it cannot start from the timesheet lines. It starts from the
          list of days that should have a line.
        - Everyone in Employees is expected to have time every working day.
          The table has no start or leaving date, so a real version would
          need one, or new hires would be flagged for days before they began.
        - One stray line dated years ago would make that day a "working day"
          and flag everyone else for it. The sample data has none.

    HOW IT WORKS
        Step 1 lists the working days. Step 2 pairs every employee with every
        working day (CROSS JOIN gives every combination), which is every
        employee-day that should exist. Step 3 keeps the pairs for which no
        timesheet line exists.

    HOW TO TRY IT
        EXEC dbo.usp_RunAllRules;
        SELECT * FROM dbo.Flags WHERE RuleCode = 'MissingTime';
        SELECT * FROM dbo.vw_Scorecard WHERE RuleCode = 'MissingTime';   -- 25 planted
*/
CREATE OR ALTER PROCEDURE dbo.usp_FlagMissingTime
AS
BEGIN
    SET NOCOUNT ON;

    -- Step 1: the working days.
    WITH WorkingDays AS
    (
        SELECT DISTINCT e.WorkDate
        FROM dbo.TimesheetEntries AS e
        WHERE e.Status IN ('Submitted', 'Approved')
          -- Days past the Monday of the same week: 0 is Monday, 4 is Friday.
          AND DATEDIFF(DAY, dbo.fn_WeekStart(e.WorkDate), e.WorkDate) <= 4
    )
    INSERT INTO dbo.Flags (RuleCode, EmployeeId, WorkDate, Severity, Reason, DollarsAtRisk)
    SELECT
        'MissingTime',
        emp.EmployeeId,
        wd.WorkDate,
        'Medium',
        CONCAT(emp.FirstName, ' ', emp.LastName, ' has no hours and no absence recorded for ',
               FORMAT(wd.WorkDate, 'MMM d, yyyy'), '.'),
        0
    -- Step 2: every employee on every working day.
    FROM WorkingDays AS wd
    CROSS JOIN dbo.Employees AS emp
    -- Step 3: keep the ones with nothing recorded, whatever the status.
    WHERE NOT EXISTS
          (SELECT 1
           FROM dbo.TimesheetEntries AS e
           WHERE e.EmployeeId = emp.EmployeeId
             AND e.WorkDate = wd.WorkDate);
END;
GO
