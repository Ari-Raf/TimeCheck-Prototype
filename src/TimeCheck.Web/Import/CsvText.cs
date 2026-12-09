using System.Text;

namespace TimeCheck.Web.Import;

/// <summary>
/// Splits CSV text into rows of fields.
///
/// A plain Split(',') is not enough because a comment can contain a comma,
/// in which case the field is wrapped in double quotes:
///     1012,24-118,"Site visit, then notes",2.5
/// Inside quotes a comma is ordinary text, and "" means one quote character.
/// </summary>
public static class CsvText
{
    public static List<List<string>> Parse(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var insideQuotes = false;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];

            if (insideQuotes)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"')
                {
                    field.Append('"');   // "" inside quotes is one quote character
                    i++;
                }
                else if (c == '"')
                {
                    insideQuotes = false;
                }
                else
                {
                    field.Append(c);
                }
            }
            else if (c == '"')
            {
                insideQuotes = true;
            }
            else if (c == ',')
            {
                row.Add(field.ToString());
                field.Clear();
            }
            else if (c == '\n')
            {
                row.Add(field.ToString());
                field.Clear();
                rows.Add(row);
                row = new List<string>();
            }
            else if (c != '\r')   // Windows line endings are \r\n; the \r is dropped
            {
                field.Append(c);
            }
        }

        // The last line of a file often has no line break after it.
        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add(row);
        }

        // Blank lines come through as a single empty field. Drop them.
        rows.RemoveAll(fields => fields.All(string.IsNullOrWhiteSpace));

        return rows;
    }

    /// <summary>
    /// The opposite of Parse for one row: joins fields with commas, putting
    /// quotes around any field that needs them. Used to write the sample file.
    /// </summary>
    public static string Line(params string[] fields)
    {
        var written = fields.Select(field =>
            field.Contains(',') || field.Contains('"') || field.Contains('\n')
                ? "\"" + field.Replace("\"", "\"\"") + "\""
                : field);

        return string.Join(",", written);
    }
}
