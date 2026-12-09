/*
    100_seed_helpers.sql

    Two helpers used only by the sample-data scripts (the 1xx files).

    fn_SampleNumber      a repeatable "random" number.
    fn_SampleWeekStart   the Monday the sample data is built around.

    Everything in the 1xx scripts is invented. No real employee, client or
    project appears anywhere.
*/

/*
    fn_SampleNumber

    Sample data should look random but be exactly the same every time it is
    loaded, so the scorecard and the screenshots never change. RAND() and
    NEWID() give different answers on every run, so they are no good here.

    Instead this turns a piece of text (the key) into a number from 0 to
    @Range - 1. The same key always gives the same number, and different keys
    give numbers that look unrelated.

    How it works: HASHBYTES scrambles the key into bytes. The first three
    bytes are read as a whole number (0 to 16,777,215), and the remainder
    after dividing by @Range brings it into the range asked for.

    Example:
        SELECT dbo.fn_SampleNumber('absent|1012|3|2', 100);   -- always the same 0-99 value
*/
CREATE FUNCTION dbo.fn_SampleNumber
(
    @Key   VARCHAR(200),
    @Range INT
)
RETURNS INT
AS
BEGIN
    RETURN CONVERT(INT, SUBSTRING(HASHBYTES('MD5', @Key), 1, 3)) % @Range;
END;
GO

/*
    fn_SampleWeekStart

    The sample data is built around today's date so the demo always looks
    current: the "sample week" is the week you are in right now, and the eight
    weeks of history are the eight weeks before it.

    The server clock may be set to UTC (Docker and Azure SQL both are), so the
    time is converted to Ontario time first. Otherwise a load on Sunday evening
    would already count as next week.
*/
CREATE FUNCTION dbo.fn_SampleWeekStart ()
RETURNS DATE
AS
BEGIN
    DECLARE @TodayInOntario DATE =
        CAST(SYSDATETIMEOFFSET() AT TIME ZONE 'Eastern Standard Time' AS DATE);

    RETURN dbo.fn_WeekStart(@TodayInOntario);
END;
GO
