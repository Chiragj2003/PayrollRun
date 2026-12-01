using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace PayrollRun.Tests.Integration;

/// <summary>
/// Builds a throwaway copy of the database from the real scripts in /database,
/// and drops it when the tests finish.
/// </summary>
// Why a separate database? Finalised payroll runs can never be deleted, so tests
// must not run payroll in the developer's PayrollDb. Building it from the same
// scripts reviewers use also proves those scripts work from scratch.
public sealed class PayrollDatabaseFixture : IAsyncLifetime
{
    private const string DatabaseName = "PayrollDb_IntegrationTests";

    // Override with an environment variable to test against a full SQL Server instance.
    private static readonly string Server =
        Environment.GetEnvironmentVariable("PAYROLL_TEST_SQLSERVER") ?? @"(localdb)\MSSQLLocalDB";

    public string ConnectionString { get; } = BuildConnectionString(DatabaseName);

    public async Task InitializeAsync()
    {
        await DropDatabaseAsync(); // leftovers from an aborted earlier run

        var scriptsFolder = FindScriptsFolder();
        await using var connection = new SqlConnection(BuildConnectionString("master"));
        await connection.OpenAsync();

        foreach (var file in new[] { "01_Schema.sql", "02_SeedData.sql", "03_StoredProcedures.sql" })
        {
            // Point the scripts at the test database instead of PayrollDb.
            var script = Regex.Replace(
                await File.ReadAllTextAsync(Path.Combine(scriptsFolder, file)), @"\bPayrollDb\b", DatabaseName);

            // "GO" is a sqlcmd/SSMS batch separator, not T-SQL, so split on it ourselves.
            foreach (var batch in Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(batch)) continue;
                await using var command = new SqlCommand(batch, connection);
                await command.ExecuteNonQueryAsync();
            }
        }
    }

    public Task DisposeAsync() => DropDatabaseAsync();

    private static async Task DropDatabaseAsync()
    {
        // Pooled connections would keep the database "in use" and block the DROP.
        SqlConnection.ClearAllPools();

        await using var connection = new SqlConnection(BuildConnectionString("master"));
        await connection.OpenAsync();
        await using var command = new SqlCommand($"""
            IF DB_ID(N'{DatabaseName}') IS NOT NULL
            BEGIN
                ALTER DATABASE [{DatabaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{DatabaseName}];
            END
            """, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static string BuildConnectionString(string database) => new SqlConnectionStringBuilder
    {
        DataSource = Server,
        InitialCatalog = database,
        IntegratedSecurity = true,
        TrustServerCertificate = true,
    }.ConnectionString;

    // Walk up from bin/Debug/net10.0 until we find the repository's /database folder.
    private static string FindScriptsFolder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "database");
            if (File.Exists(Path.Combine(candidate, "01_Schema.sql")))
                return candidate;
        }
        throw new DirectoryNotFoundException("Could not find the /database scripts folder.");
    }
}
