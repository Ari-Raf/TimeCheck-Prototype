/*
    207_rule_rate_mismatch.sql
    Rule 7 of 9: RateMismatch

    WHAT IT CHECKS
        A line charged under a labor code that is different from the one the
        employee is assigned under on that project.

    WHY IT MATTERS TO AN INVOICE
        The labor code decides the billing rate. An EIT whose hours go in
        under Project Engineer is billed at $158 instead of $115, and the
        client's agreement says $115. The reverse loses the firm money.

    READS
        vw_EntryDetails (the line and the labor code it was charged under)
        and ProjectAssignments (the labor code the employee should charge
        under on that project). Only lines with Status 'Submitted' or
        'Approved'.

    WRITES
        One row in Flags per mismatched line:
            RuleCode       'RateMismatch'
            EntryId        the line
            Severity       'High'
            Reason         the code charged and the code assigned
            DollarsAtRisk  the difference between what was billed and what
                           should have been billed:
                           Hours x (rate charged - rate of the assigned code),
                           as a positive number.

    EDGE CASES
        - The comparison is with the ASSIGNMENT, not with the employee's
          usual labor code (Employees.DefaultLaborCodeId). A few
          assignments in the sample data (3 of 159) use a different code on
          purpose, and those lines are correct.
        - An employee with no assignment on the project at all is the
          OutOfPattern rule's job, not this one. The inner JOIN to
          ProjectAssignments drops those lines here.
        - Overhead projects have no assignments, so they never match.
        - The dollars are the size of the error whichever way it goes. Billed
          too high or too low, the invoice is wrong by that amount.

    HOW IT WORKS
        Each line is joined to the employee's assignment on the same project.
        A line whose labor code is not the assignment's labor code is flagged.
        fn_BillingRate looks up what the assigned code would have billed at
        on the work date, so the two rates can be subtracted.

    HOW TO TRY IT
        EXEC dbo.usp_RunAllRules;
        SELECT * FROM dbo.Flags WHERE RuleCode = 'RateMismatch';
        SELECT * FROM dbo.vw_Scorecard WHERE RuleCode = 'RateMismatch';   -- 20 planted
*/
CREATE OR ALTER PROCEDURE dbo.usp_FlagRateMismatch
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO dbo.Flags (RuleCode, EntryId, Severity, Reason, DollarsAtRisk)
    SELECT
        'RateMismatch',
        e.EntryId,
        'High',
        CONCAT('Charged as ', e.LaborCode, ', but ', e.EmployeeName, ' is assigned to ', e.ProjectNumber,
               ' as ', assigned.Code, '.'),
        -- ABS() drops the minus sign when the line was billed too low.
        ABS(CAST(e.Hours * (e.HourlyRate - dbo.fn_BillingRate(pa.LaborCodeId, e.WorkDate)) AS DECIMAL(12,2)))
    FROM dbo.vw_EntryDetails AS e
    -- JOIN, not LEFT JOIN: a line with no assignment drops out here.
    JOIN dbo.ProjectAssignments AS pa
        ON pa.ProjectId = e.ProjectId
       AND pa.EmployeeId = e.EmployeeId
    -- Only needed to show the assigned code's short name in the Reason.
    JOIN dbo.LaborCodes AS assigned ON assigned.LaborCodeId = pa.LaborCodeId
    WHERE e.Status IN ('Submitted', 'Approved')
      AND e.LaborCodeId <> pa.LaborCodeId;
END;
GO
