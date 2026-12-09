/*
    310_check_actions.sql

    The two things a project manager can do on the Check screen that change
    timesheets. (Dismissing a flag only changes the flag, so it is a single
    UPDATE in the site's code and needs no procedure.)

    usp_FixFlag                send the hours back to the employee to correct
    usp_ApproveUnflaggedHours  approve everything that has no open flag
*/

/*
    usp_FixFlag

    "Fix" means: this is wrong, send it back. The timesheet line returns to
    Draft, which takes it off payroll and invoices until the employee has
    corrected and confirmed it again on the Capture screen. The flag is marked
    Fixed.

    If the corrected line is still wrong when it is next audited, it gets a
    new flag. Fixed is a record that someone acted, not a promise that the
    problem is gone.

    A flag on a whole day (too many hours in a day) sends back every line the
    employee has on that day. A flag for a day with no hours has nothing to
    send back, so only the flag changes.
*/
CREATE OR ALTER PROCEDURE dbo.usp_FixFlag
    @FlagId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @EntryId INT, @EmployeeId INT, @WorkDate DATE;

    SELECT @EntryId = f.EntryId, @EmployeeId = f.EmployeeId, @WorkDate = f.WorkDate
    FROM dbo.Flags AS f
    WHERE f.FlagId = @FlagId
      AND f.Status = 'Open';

    -- Already fixed or dismissed (for example the button was clicked twice).
    IF @@ROWCOUNT = 0
        RETURN;

    BEGIN TRANSACTION;

    -- Source 'Suggested' with Status 'Draft' means "a suggestion nobody has
    -- confirmed", and usp_SuggestWeek is free to replace those. A line that
    -- was confirmed and is now being sent back is not that, so it becomes
    -- 'Manual': from here on it is the employee's own line to correct.
    UPDATE e
    SET e.Status = 'Draft',
        e.Source = CASE WHEN e.Source = 'Suggested' THEN 'Manual' ELSE e.Source END,
        e.SuggestedFrom = NULL
    FROM dbo.TimesheetEntries AS e
    WHERE e.Status <> 'Draft'
      AND (   e.EntryId = @EntryId
           OR (@EntryId IS NULL AND e.EmployeeId = @EmployeeId AND e.WorkDate = @WorkDate));

    -- The line may have other open flags from other rules. Sending it back
    -- deals with all of them at once.
    UPDATE f
    SET f.Status = 'Fixed'
    FROM dbo.Flags AS f
    WHERE f.Status = 'Open'
      AND (f.FlagId = @FlagId OR f.EntryId = @EntryId);

    COMMIT TRANSACTION;
END;
GO

/*
    usp_ApproveUnflaggedHours

    Approves every Submitted line that has no open flag, for one project
    manager's projects or for all of them. Lines with an open flag stay
    Submitted until the flag is fixed or dismissed.

    This is the step that moves hours from Check to Export: only Approved
    hours reach payroll and invoices.

    Returns one row with the number of lines approved.
*/
CREATE OR ALTER PROCEDURE dbo.usp_ApproveUnflaggedHours
    @ProjectManagerId INT = NULL   -- NULL = every project manager
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE e
    SET e.Status = 'Approved'
    FROM dbo.TimesheetEntries AS e
    JOIN dbo.Projects AS pr ON pr.ProjectId = e.ProjectId
    WHERE e.Status = 'Submitted'
      AND (@ProjectManagerId IS NULL OR pr.ProjectManagerId = @ProjectManagerId)
      AND NOT EXISTS
          (SELECT 1
           FROM dbo.Flags AS f
           WHERE f.Status = 'Open'
             AND (   f.EntryId = e.EntryId
                  OR (f.EntryId IS NULL AND f.EmployeeId = e.EmployeeId AND f.WorkDate = e.WorkDate)));

    SELECT @@ROWCOUNT AS LinesApproved;
END;
GO
