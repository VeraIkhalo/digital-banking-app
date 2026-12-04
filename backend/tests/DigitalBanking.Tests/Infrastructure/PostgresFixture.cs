using DigitalBanking.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace DigitalBanking.Tests.Infrastructure;

/// <summary>
/// Creates a brand-new, uniquely named PostgreSQL database for the test run, applies the real
/// migrations (including the system cash account and append-only triggers), and drops it afterwards.
///
/// Why a real database instead of EF's InMemory provider? The rules under test depend on things
/// only a real database does: transactions and rollback, xmin row versions, unique indexes,
/// CHECK constraints and triggers. InMemory would make those tests pass for the wrong reasons.
///
/// Connection: env var TEST_DB_CONNECTION, else the API's own connection string
/// (user secrets / appsettings.Development.json). Only the database name is replaced.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    public string ConnectionString { get; }

    public PostgresFixture()
    {
        var config = new ConfigurationBuilder()
            .AddJsonFile(FindApiSettings(), optional: true)
            .AddUserSecrets<Program>(optional: true)
            .AddEnvironmentVariables()
            .Build();

        var baseConnection = config["TEST_DB_CONNECTION"] ?? config.GetConnectionString("Default")
            ?? throw new InvalidOperationException(
                "No database configured for tests. Set TEST_DB_CONNECTION or the API's ConnectionStrings:Default user secret.");

        ConnectionString = new NpgsqlConnectionStringBuilder(baseConnection)
        {
            Database = $"digitalbanking_tests_{Guid.NewGuid():N}"[..40],
            Pooling = true,
            IncludeErrorDetail = true
        }.ConnectionString;
    }

    public AppDbContext CreateContext(params IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString)
            .AddInterceptors(interceptors)
            .Options;
        return new AppDbContext(options);
    }

    public async Task InitializeAsync()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();   // creates the database, then runs the real migrations
    }

    public async Task DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        await using var db = CreateContext();
        await db.Database.EnsureDeletedAsync();
    }

    private static string FindApiSettings()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DigitalBanking.slnx")))
            dir = dir.Parent;
        return dir is null
            ? "appsettings.Development.json"
            : Path.Combine(dir.FullName, "src", "DigitalBanking.Api", "appsettings.Development.json");
    }
}

[CollectionDefinition(Name)]
public class DatabaseCollection : ICollectionFixture<PostgresFixture>
{
    // All DB tests share one database and run sequentially (one xUnit collection).
    public const string Name = "Database";
}
