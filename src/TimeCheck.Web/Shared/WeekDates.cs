namespace TimeCheck.Web.Shared;

/// <summary>Timesheet weeks run Monday to Sunday, the same as dbo.fn_WeekStart in the database.</summary>
public static class WeekDates
{
    public static DateTime MondayOf(DateTime date)
    {
        // DayOfWeek counts Sunday as 0, so shift it to make Monday 0 and Sunday 6.
        var daysPastMonday = ((int)date.DayOfWeek + 6) % 7;
        return date.Date.AddDays(-daysPastMonday);
    }
}
