using Microsoft.Data.SqlClient;

namespace TimeCheck.Web.Data;

/// <summary>
/// The one place that knows how to reach the database. Every screen asks this
/// class for a connection, so moving from a local SQL Server to Azure SQL
/// means changing the connection string in configuration and nothing else.
/// </summary>
public class DbConnectionFactory
{
    public DbConnectionFactory(string connectionString)
    {
        ConnectionString = connectionString;
    }

    public string ConnectionString { get; }

    /// <summary>
    /// Returns a new, closed connection. Dapper opens it on first use, and the
    /// caller's "using" statement closes it.
    /// </summary>
    public SqlConnection Create()
    {
        return new SqlConnection(ConnectionString);
    }
}
