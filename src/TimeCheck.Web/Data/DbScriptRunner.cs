using Dapper;
using Microsoft.Data.SqlClient;

namespace TimeCheck.Web.Data;

/// <summary>
/// Builds the database by running the .sql files in the /db folder in
/// file-name order. The scripts are the source of truth for the schema, the
/// sample data and the audit rules; this class only plays them back, the same
/// way you would by opening each file in SSMS and pressing Execute.
///
/// "Load sample week" on the Home page calls RunAllAsync, which is why the
/// button always leaves the demo in the same state.
/// </summary>
public class DbScriptRunner
{
    private readonly DbConnectionFactory _db;
    private readonly string _scriptsFolder;

    public DbScriptRunner(DbConnectionFactory db, string scriptsFolder)
    {
        _db = db;
        _scriptsFolder = scriptsFolder;
    }

    /// <summary>
    /// Runs the scripts and returns the file names in the order they ran.
    /// </summary>
    /// <param name="shouldRun">
    /// Optional filter on the file name. The tests use it to build the tables
    /// and rules without loading the sample data.
    /// </param>
    public async Task<List<string>> RunAllAsync(Func<string, bool>? shouldRun = null)
    {
        if (!Directory.Exists(_scriptsFolder))
        {
            throw new InvalidOperationException(
                $"The database scripts folder was not found: {_scriptsFolder}. Check 'DbScriptsFolder' in appsettings.json.");
        }

        await CreateDatabaseIfMissingAsync();

        // Ordinal sorting keeps 001, 002 ... 900 in numeric order because
        // every script name starts with a three-digit number.
        var scriptPaths = Directory.GetFiles(_scriptsFolder, "*.sql")
            .OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal)
            .ToList();

        var scriptsRun = new List<string>();

        // One connection for the whole run, so a temporary table created in a
        // script is still there for the rest of that script.
        using var connection = _db.Create();
        await connection.OpenAsync();

        foreach (var scriptPath in scriptPaths)
        {
            var fileName = Path.GetFileName(scriptPath);
            if (shouldRun != null && !shouldRun(fileName))
            {
                continue;
            }

            var scriptText = await File.ReadAllTextAsync(scriptPath);

            try
            {
                foreach (var batch in SplitIntoBatches(scriptText))
                {
                    await connection.ExecuteAsync(batch, commandTimeout: 120);
                }
            }
            catch (SqlException ex)
            {
                // Say which file broke; the SQL error alone does not.
                throw new InvalidOperationException($"{fileName} failed: {ex.Message}", ex);
            }

            scriptsRun.Add(fileName);
        }

        return scriptsRun;
    }

    /// <summary>
    /// Splits a script on lines that contain only GO. GO is not T-SQL: it is an
    /// instruction to tools like SSMS and sqlcmd to send what came before as
    /// one batch. SQL Server itself rejects it, so we do the splitting here.
    /// </summary>
    public static List<string> SplitIntoBatches(string scriptText)
    {
        var batches = new List<string>();
        var currentBatch = new List<string>();

        foreach (var line in scriptText.Split('\n'))
        {
            if (line.Trim().Equals("GO", StringComparison.OrdinalIgnoreCase))
            {
                AddBatchIfNotEmpty(batches, currentBatch);
                currentBatch.Clear();
            }
            else
            {
                currentBatch.Add(line);
            }
        }

        // A script does not have to end with GO.
        AddBatchIfNotEmpty(batches, currentBatch);
        return batches;
    }

    private static void AddBatchIfNotEmpty(List<string> batches, List<string> lines)
    {
        var batch = string.Join('\n', lines).Trim();
        if (batch.Length > 0)
        {
            batches.Add(batch);
        }
    }

    private async Task CreateDatabaseIfMissingAsync()
    {
        // The TimeCheck database may not exist yet, so connect to master (which
        // always exists) to create it.
        var builder = new SqlConnectionStringBuilder(_db.ConnectionString);
        var databaseName = builder.InitialCatalog;
        builder.InitialCatalog = "master";

        // CREATE DATABASE cannot take its name as a parameter, so the name is
        // passed in as a parameter and QUOTENAME makes it safe to put in the
        // statement.
        //
        // The check reads sys.databases and does not use DB_ID(). On Azure SQL,
        // DB_ID() asked from master knows nothing about other databases, so it
        // said "missing" for a database that was there and the CREATE failed.
        const string sql = """
            IF NOT EXISTS (SELECT 1 FROM sys.databases WHERE name = @DatabaseName)
            BEGIN
                DECLARE @Sql NVARCHAR(300) = N'CREATE DATABASE ' + QUOTENAME(@DatabaseName);
                EXEC (@Sql);
            END
            """;

        using var connection = new SqlConnection(builder.ConnectionString);
        await connection.ExecuteAsync(sql, new { DatabaseName = databaseName });
    }
}
