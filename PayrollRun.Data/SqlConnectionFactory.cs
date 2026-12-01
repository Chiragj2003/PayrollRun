using Microsoft.Data.SqlClient;

namespace PayrollRun.Data;

/// <summary>
/// The one place that knows the connection string and creates connections.
/// </summary>
// Registered as a singleton: it only holds a string. Each repository call opens a
// fresh connection and disposes it straight away. That is cheap because ADO.NET
// pools the real network connections behind the scenes, and it means no
// connection is ever shared between concurrent requests.
public sealed class SqlConnectionFactory
{
    private readonly string _connectionString;

    public SqlConnectionFactory(string connectionString)
    {
        // Fail at startup with a clear message rather than on the first request.
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("Connection string 'PayrollDb' is not configured.", nameof(connectionString));
        _connectionString = connectionString;
    }

    public async Task<SqlConnection> OpenConnectionAsync(CancellationToken cancellationToken)
    {
        var connection = new SqlConnection(_connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch
        {
            // Don't leak the connection object if opening fails.
            await connection.DisposeAsync();
            throw;
        }
    }
}
