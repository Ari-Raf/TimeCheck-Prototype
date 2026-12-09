using TimeCheck.Web.Import;

namespace TimeCheck.Tests;

/// <summary>
/// The CSV reader behind the Import screen. These tests need no database.
/// </summary>
public class CsvTextTests
{
    [Fact]
    public void Parse_SplitsRowsAndFields()
    {
        var rows = CsvText.Parse("a,b,c\r\n1,2,3\r\n");

        Assert.Equal(2, rows.Count);
        Assert.Equal(new[] { "a", "b", "c" }, rows[0]);
        Assert.Equal(new[] { "1", "2", "3" }, rows[1]);
    }

    [Fact]
    public void Parse_KeepsACommaInsideQuotesAsText()
    {
        var rows = CsvText.Parse("1012,\"Site visit, then notes\",2.5");

        Assert.Equal(new[] { "1012", "Site visit, then notes", "2.5" }, rows[0]);
    }

    [Fact]
    public void Parse_ReadsTwoQuotesInsideQuotesAsOne()
    {
        var rows = CsvText.Parse("\"Marked \"\"urgent\"\" by client\",1");

        Assert.Equal("Marked \"urgent\" by client", rows[0][0]);
    }

    [Fact]
    public void Parse_SkipsBlankLines()
    {
        var rows = CsvText.Parse("a,b\n\n1,2\n\n");

        Assert.Equal(2, rows.Count);
    }

    [Fact]
    public void Line_WritesWhatParseReadsBack()
    {
        var fields = new[] { "1012", "Site visit, then notes", "Marked \"urgent\"" };

        var rows = CsvText.Parse(CsvText.Line(fields));

        Assert.Equal(fields, rows[0]);
    }
}
