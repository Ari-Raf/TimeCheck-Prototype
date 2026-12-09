using System.Globalization;
using System.Text;

namespace TimeCheck.Web.Shared;

/// <summary>
/// How values are written on screen, in Excel and on the PDF. Kept in one
/// place so a date or a dollar amount looks the same everywhere.
/// </summary>
public static class Display
{
    /// <summary>1250.5 becomes "$1,251". Whole dollars: the screens are for scanning, not accounting.</summary>
    public static string Dollars(decimal amount)
    {
        return amount.ToString("$#,##0", CultureInfo.InvariantCulture);
    }

    /// <summary>1250.5 becomes "$1,250.50". Used on the draft invoice, where cents matter.</summary>
    public static string DollarsAndCents(decimal amount)
    {
        return amount.ToString("$#,##0.00", CultureInfo.InvariantCulture);
    }

    /// <summary>7.5 stays "7.5", 8.00 becomes "8" and 1946.5 becomes "1,946.5".</summary>
    public static string Hours(decimal hours)
    {
        return hours.ToString("#,##0.##", CultureInfo.InvariantCulture);
    }

    /// <summary>"Dec 7, 2026"</summary>
    public static string Date(DateTime date)
    {
        return date.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
    }

    /// <summary>"Dec 7"</summary>
    public static string ShortDate(DateTime date)
    {
        return date.ToString("MMM d", CultureInfo.InvariantCulture);
    }

    /// <summary>The form dates take in links and form fields: "2026-12-07".</summary>
    public static string IsoDate(DateTime date)
    {
        return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Turns a rule code into words: "ClosedPhase" becomes "Closed phase".
    /// Rule names are worked out from the code, not kept in a list, so a new
    /// audit rule shows up with a readable name without touching any C#.
    /// </summary>
    public static string RuleName(string ruleCode)
    {
        var words = new StringBuilder();

        foreach (var letter in ruleCode)
        {
            // A capital letter in the middle starts a new word.
            if (char.IsUpper(letter) && words.Length > 0)
            {
                words.Append(' ');
                words.Append(char.ToLowerInvariant(letter));
            }
            else
            {
                words.Append(letter);
            }
        }

        return words.ToString();
    }
}
