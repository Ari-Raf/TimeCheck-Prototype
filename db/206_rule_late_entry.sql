/*
    206_rule_late_entry.sql
    Rule 6 of 9: LateEntry

    WHAT IT CHECKS
        A timesheet line entered more than 7 days after the day the work was
        done.

    WHY IT MATTERS TO AN INVOICE
        Hours typed in a week or more later are written from memory, so the
        project, the phase and the number of hours are all less reliable.
        They also tend to arrive after the billing period has closed, which
        means a late addition to an invoice or hours that are never billed.

    READS
        vw_EntryDetails. Only lines with Status 'Submitted' or 'Approved'.
        WorkDate (when the work was done) is compared with EnteredAt (when
        the line was typed in).

    WRITES
        One row in Flags per late line:
            RuleCode       'LateEntry'
            EntryId        the line
            Severity       'Medium'
            Reason         how many days late, with both dates
            DollarsAtRisk  the line's BillableAmount

    EDGE CASES
        - Exactly 7 days is allowed. The rule is "more than 7".
        - Whole days are counted, not hours. DATEDIFF(DAY, ...) counts the
          midnights between the two, so work on the 1st entered at any time
          on the 8th is 7 days and is allowed.

    HOW IT WORKS
        The shortest rule of the nine: every audited line, with one extra
        condition in the WHERE.

    HOW TO TRY IT
        EXEC dbo.usp_RunAllRules;
        SELECT * FROM dbo.Flags WHERE RuleCode = 'LateEntry';
        SELECT * FROM dbo.vw_Scorecard WHERE RuleCode = 'LateEntry';   -- 25 planted
*/
CREATE OR ALTER PROCEDURE dbo.usp_FlagLateEntry
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO dbo.Flags (RuleCode, EntryId, Severity, Reason, DollarsAtRisk)
    SELECT
        'LateEntry',
        e.EntryId,
        'Medium',
        CONCAT('Entered ', DATEDIFF(DAY, e.WorkDate, e.EnteredAt), ' days after the work date (worked ',
               FORMAT(e.WorkDate, 'MMM d, yyyy'), ', entered ', FORMAT(e.EnteredAt, 'MMM d, yyyy'), ').'),
        e.BillableAmount
    FROM dbo.vw_EntryDetails AS e
    WHERE e.Status IN ('Submitted', 'Approved')
      AND DATEDIFF(DAY, e.WorkDate, e.EnteredAt) > 7;
END;
GO
