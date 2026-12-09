/*
    209_rule_blank_comment.sql
    Rule 9 of 9: BlankComment

    WHAT IT CHECKS
        Billable hours with no comment saying what was done.

    WHY IT MATTERS TO AN INVOICE
        The comment is the backup a client sees when they question an
        invoice. "3.5 hours" with nothing beside it is the line they dispute,
        and weeks later nobody remembers what it was for.

    READS
        vw_EntryDetails. Only lines with Status 'Submitted' or 'Approved'.

    WRITES
        One row in Flags per line:
            RuleCode       'BlankComment'
            EntryId        the line
            Severity       'Medium'
            Reason         the hours and the date
            DollarsAtRisk  the line's BillableAmount

    EDGE CASES
        - Billable means a client project (ChargeType = 'Regular'). A blank
          comment on a vacation day does not matter to any invoice.
        - "No comment" is three different things in the data: NULL, an empty
          string '', and a string of spaces '   '. All three were planted.
          A rule that only checks IS NULL catches about a third of them.
        - The rule checks that there is a comment, not that it is a useful
          one. "x" passes.

    HOW IT WORKS
        LTRIM(RTRIM(Comment)) takes the spaces off both ends, which turns
        '   ' into ''. NULLIF(x, '') turns '' into NULL. After those two
        steps all three kinds of blank are NULL, so one IS NULL test covers
        them.

    HOW TO TRY IT
        EXEC dbo.usp_RunAllRules;
        SELECT * FROM dbo.Flags WHERE RuleCode = 'BlankComment';
        SELECT * FROM dbo.vw_Scorecard WHERE RuleCode = 'BlankComment';   -- 20 planted
*/
CREATE OR ALTER PROCEDURE dbo.usp_FlagBlankComment
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO dbo.Flags (RuleCode, EntryId, Severity, Reason, DollarsAtRisk)
    SELECT
        'BlankComment',
        e.EntryId,
        'Medium',
        CONCAT(FORMAT(e.Hours, '0.0#'), ' billable hours on ', FORMAT(e.WorkDate, 'MMM d, yyyy'), ' with no comment.'),
        e.BillableAmount
    FROM dbo.vw_EntryDetails AS e
    WHERE e.Status IN ('Submitted', 'Approved')
      AND e.ChargeType = 'Regular'
      AND NULLIF(LTRIM(RTRIM(e.Comment)), '') IS NULL;
END;
GO
