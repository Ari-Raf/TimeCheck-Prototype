/*
    006_functions.sql

    Two small helpers that many scripts and screens share.

    fn_BillingRate   what is an hour under this labor code billed at on this date?
    fn_WeekStart     which Monday does this date's week start on?
*/

/*
    fn_BillingRate

    Every "dollars at risk" figure and every invoice line needs the billing
    rate, so the lookup lives in one place instead of being repeated in each
    audit rule.

    Example:
        SELECT e.Hours * dbo.fn_BillingRate(e.LaborCodeId, e.WorkDate) AS Amount
        FROM dbo.TimesheetEntries AS e;

    Returns 0 when the labor code has no rate on or before the date.
*/
CREATE FUNCTION dbo.fn_BillingRate
(
    @LaborCodeId INT,
    @WorkDate    DATE
)
RETURNS DECIMAL(9,2)
AS
BEGIN
    DECLARE @HourlyRate DECIMAL(9,2);

    -- A labor code can have several rates over time. The one that applies is
    -- the most recent rate that had already started on the work date.
    SELECT TOP (1) @HourlyRate = HourlyRate
    FROM dbo.BillingRates
    WHERE LaborCodeId = @LaborCodeId
      AND EffectiveFrom <= @WorkDate
    ORDER BY EffectiveFrom DESC;

    RETURN ISNULL(@HourlyRate, 0);
END;
GO

/*
    fn_WeekStart

    Timesheets run Monday to Sunday. This returns the Monday of the week a
    date falls in.

    How it works: 1 January 1900 was a Monday. Counting the days from then to
    @Date and taking the remainder after dividing by 7 gives how many days
    @Date is past a Monday (0 for Monday, 6 for Sunday). Stepping back that
    many days lands on the Monday. This does not depend on the server's
    language or DATEFIRST setting, which DATEPART(WEEKDAY, ...) does.

    Example:
        SELECT dbo.fn_WeekStart('2026-12-10');   -- Thursday, returns 2026-12-07
*/
CREATE FUNCTION dbo.fn_WeekStart
(
    @Date DATE
)
RETURNS DATE
AS
BEGIN
    RETURN DATEADD(DAY, -(DATEDIFF(DAY, '19000101', @Date) % 7), @Date);
END;
GO
