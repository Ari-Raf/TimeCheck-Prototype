using TimeCheck.Web.Data;

namespace TimeCheck.Tests;

/// <summary>
/// The script runner has to split .sql files on GO the same way SSMS does.
/// If it gets this wrong, the database build fails or, worse, skips a batch.
/// These tests need no database.
/// </summary>
public class DbScriptRunnerTests
{
    [Fact]
    public void SplitIntoBatches_SplitsOnGoLines()
    {
        var script = "CREATE TABLE A (Id INT);\nGO\nCREATE TABLE B (Id INT);\nGO\n";

        var batches = DbScriptRunner.SplitIntoBatches(script);

        Assert.Equal(2, batches.Count);
        Assert.Equal("CREATE TABLE A (Id INT);", batches[0]);
        Assert.Equal("CREATE TABLE B (Id INT);", batches[1]);
    }

    [Fact]
    public void SplitIntoBatches_KeepsLastBatchWhenScriptDoesNotEndWithGo()
    {
        var script = "SELECT 1;\nGO\nSELECT 2;";

        var batches = DbScriptRunner.SplitIntoBatches(script);

        Assert.Equal(2, batches.Count);
        Assert.Equal("SELECT 2;", batches[1]);
    }

    [Fact]
    public void SplitIntoBatches_HandlesWindowsLineEndingsAndLowercaseGo()
    {
        var script = "SELECT 1;\r\ngo\r\nSELECT 2;\r\n";

        var batches = DbScriptRunner.SplitIntoBatches(script);

        Assert.Equal(2, batches.Count);
        Assert.Equal("SELECT 1;", batches[0]);
    }

    [Fact]
    public void SplitIntoBatches_DoesNotSplitOnGoInsideALine()
    {
        // "GO" only counts when it is alone on its line. Words such as
        // CATEGORY or a comment mentioning GO must not end the batch.
        var script = "SELECT 'GO' AS Word; -- GO is fine here\nSELECT Category FROM T;";

        var batches = DbScriptRunner.SplitIntoBatches(script);

        Assert.Single(batches);
    }
}
