/*
    210_run_all_rules.sql

    usp_RunAllRules runs the whole audit: every rule, in order, in one go.
    The site calls it after sample data is loaded, after a timesheet is
    confirmed, after a CSV import, and from the "Run audit" button.

    What happens to flags that already exist:
      Open       thrown away and rebuilt. If the timesheet has been corrected
                 the flag simply does not come back.
      Dismissed  kept, and the same problem is not raised again. A project
                 manager has already said it is fine.
      Fixed      kept as history. If the line is still wrong the next time it
                 is audited, it gets a new Open flag.

    TO ADD A NEW RULE
      1. Write dbo.usp_FlagYourRule in a new 2xx script (copy 201 as a start).
      2. Add one EXEC line below.
    Nothing else needs to change: the Check screen, the chart and the
    scorecard all pick up the new RuleCode on their own.
*/
CREATE OR ALTER PROCEDURE dbo.usp_RunAllRules
AS
BEGIN
    SET NOCOUNT ON;
    -- All or nothing: if one rule fails, the old flags are put back.
    SET XACT_ABORT ON;

    BEGIN TRANSACTION;

    DELETE FROM dbo.Flags
    WHERE Status = 'Open';

    EXEC dbo.usp_FlagClosedPhase;     -- 1
    EXEC dbo.usp_FlagOverBudget;      -- 2
    EXEC dbo.usp_FlagImpossibleDay;   -- 3
    EXEC dbo.usp_FlagMissingTime;     -- 4
    EXEC dbo.usp_FlagDuplicate;       -- 5
    EXEC dbo.usp_FlagLateEntry;       -- 6
    EXEC dbo.usp_FlagRateMismatch;    -- 7
    EXEC dbo.usp_FlagOutOfPattern;    -- 8
    EXEC dbo.usp_FlagBlankComment;    -- 9

    -- Take out any new flag that repeats one a project manager dismissed.
    -- Doing it here, once, keeps every rule above short: a rule only has to
    -- say what is wrong, not remember what has been dismissed.
    DELETE newflag
    FROM dbo.Flags AS newflag
    WHERE newflag.Status = 'Open'
      AND EXISTS
          (SELECT 1
           FROM dbo.Flags AS dismissed
           WHERE dismissed.Status = 'Dismissed'
             AND dismissed.RuleCode = newflag.RuleCode
             AND (   dismissed.EntryId = newflag.EntryId                 -- same timesheet line
                  OR (dismissed.EntryId IS NULL AND newflag.EntryId IS NULL   -- or same employee and day
                      AND dismissed.EmployeeId = newflag.EmployeeId
                      AND dismissed.WorkDate = newflag.WorkDate)));

    COMMIT TRANSACTION;
END;
GO
