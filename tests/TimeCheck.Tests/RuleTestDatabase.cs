using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using TimeCheck.Web.Data;

namespace TimeCheck.Tests;

/// <summary>
/// Builds a separate database, TimeCheck_Tests, for the audit rule tests.
///
/// It is made from the same /db scripts as the real one, but only the
/// schema (0xx) and the audit rules (2xx). The sample data (1xx) is left
/// out: each test adds the three or four rows it needs, so it is obvious
/// from the test alone why a line should or should not be flagged.
///
/// The demo database (TimeCheck) is never touched, so running the tests
/// does not disturb a demo in progress.
///
/// xUnit creates one of these, once, and shares it with every test class
/// marked [Collection("Rule tests")].
/// </summary>
public class RuleTestDatabase : IAsyncLifetime
{
    public const string DatabaseName = "TimeCheck_Tests";

    public DbConnectionFactory Db { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        // Same places the web site looks, so if the site can reach SQL Server
        // the tests can too: appsettings.json, then the web project's user
        // secrets, then environment variables.
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddUserSecrets(typeof(DbConnectionFactory).Assembly, optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration.GetConnectionString("TimeCheck")
            ?? throw new InvalidOperationException("Connection string 'TimeCheck' is missing. See the readme.");

        // Same server and login, different database.
        var testConnection = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = DatabaseName };

        Db = new DbConnectionFactory(testConnection.ConnectionString);

        var scriptRunner = new DbScriptRunner(Db, FindDbFolder());
        await scriptRunner.RunAllAsync(fileName => fileName.StartsWith('0') || fileName.StartsWith('2'));
    }

    public Task DisposeAsync()
    {
        return Task.CompletedTask;   // the test database is left in place; the next run rebuilds it
    }

    /// <summary>Walks up from the test's bin folder until it finds the repository's /db folder.</summary>
    private static string FindDbFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);

        while (folder != null)
        {
            var candidate = Path.Combine(folder.FullName, "db");
            if (File.Exists(Path.Combine(candidate, "001_drop_everything.sql")))
            {
                return candidate;
            }

            folder = folder.Parent;
        }

        throw new InvalidOperationException("Could not find the /db folder above " + AppContext.BaseDirectory);
    }
}

/// <summary>
/// Puts the rule test classes in one group. xUnit runs the tests in a group
/// one at a time, which matters here because they share one database.
/// </summary>
[CollectionDefinition("Rule tests")]
public class RuleTestCollection : ICollectionFixture<RuleTestDatabase>
{
}
