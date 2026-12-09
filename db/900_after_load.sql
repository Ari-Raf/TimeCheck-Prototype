/*
    900_after_load.sql

    The last script. By now the tables, the sample data, the audit rules and
    the Capture procedure all exist, so the pipeline can be run once to leave
    the demo ready to click through:

      - Capture: pre-fill the sample week for every employee.
      - Check:   audit the eight weeks of history.
*/
DECLARE @SampleWeekStart DATE = dbo.fn_SampleWeekStart();

EXEC dbo.usp_SuggestWeek @WeekStart = @SampleWeekStart;
EXEC dbo.usp_RunAllRules;
GO
