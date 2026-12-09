/*
    203_rule_impossible_day.sql
    Rule 3 of 9: ImpossibleDay

    WHAT IT CHECKS
        More than 16 hours recorded by one employee on one day.

    WHY IT MATTERS TO AN INVOICE
        Nobody works a 17-hour day on design drawings. A total like that is
        almost always a typing slip (14.5 for 4.5) and the extra hours are
        billed to a client at full rate unless someone catches it.

    READS
        vw_EntryDetails. Only lines with Status 'Submitted' or 'Approved'
        (Draft lines are not audited yet). Hours are added up per employee
        and day, across all projects, Overhead included.

    WRITES
        One row in Flags per employee per day, not one per line. The day is
        what is wrong, so the flag points at the day:
            RuleCode       'ImpossibleDay'
            EntryId        left out (NULL)
            EmployeeId     the employee
            WorkDate       the day
            Severity       'High'
            Reason         the employee, the day's total and the date
            DollarsAtRisk  the billable value of that day: SUM(BillableAmount)

    EDGE CASES
        - Exactly 16.0 hours is allowed. The rule is "more than 16".
        - The rule cannot tell which line on the day is the wrong one, so it
          holds the whole day back until a project manager has looked.

    HOW IT WORKS
        GROUP BY puts each employee's lines for one day in one pile and
        SUM(Hours) adds the pile up. HAVING is a WHERE that runs after the
        adding up, so it can keep only the piles over 16 hours.

    HOW TO TRY IT
        EXEC dbo.usp_RunAllRules;
        SELECT * FROM dbo.Flags WHERE RuleCode = 'ImpossibleDay';
        SELECT * FROM dbo.vw_Scorecard WHERE RuleCode = 'ImpossibleDay';   -- 15 planted
*/
CREATE OR ALTER PROCEDURE dbo.usp_FlagImpossibleDay
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO dbo.Flags (RuleCode, EmployeeId, WorkDate, Severity, Reason, DollarsAtRisk)
    SELECT
        'ImpossibleDay',
        e.EmployeeId,
        e.WorkDate,
        'High',
        CONCAT(e.EmployeeName, ' has ', FORMAT(SUM(e.Hours), '0.##'), ' hours on ', FORMAT(e.WorkDate, 'MMM d, yyyy'),
               '. More than 16 hours in one day is almost certainly a typing mistake.'),
        SUM(e.BillableAmount)
    FROM dbo.vw_EntryDetails AS e
    -- Draft lines are still on the employee's desk, so they are not audited yet.
    WHERE e.Status IN ('Submitted', 'Approved')
    -- EmployeeName is in the GROUP BY only so that it can be used in the
    -- Reason. One employee has one name, so it does not change the piles.
    GROUP BY e.EmployeeId, e.EmployeeName, e.WorkDate
    HAVING SUM(e.Hours) > 16;
END;
GO
