using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace DigitalBanking.Tests.Infrastructure;

/// <summary>Simulates a crash at the last moment, right before EF writes to the database.</summary>
public sealed class FailOnSaveInterceptor : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
        => throw new InvalidOperationException("Simulated failure during save");
}

/// <summary>
/// Simulates another request updating the same account between our read and our write.
/// Before each of the first <paramref name="times"/> saves, it bumps the account row on a separate
/// connection (a no-op UPDATE still creates a new row version, so xmin changes).
/// </summary>
public sealed class ConcurrentWriterInterceptor(string connectionString, Guid accountId, int times) : SaveChangesInterceptor
{
    public int Interferences { get; private set; }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
    {
        if (Interferences < times)
        {
            Interferences++;
            await using var conn = new NpgsqlConnection(connectionString);
            await conn.OpenAsync(ct);
            await using var cmd = new NpgsqlCommand("""UPDATE "Accounts" SET "Balance" = "Balance" WHERE "Id" = @id""", conn);
            cmd.Parameters.AddWithValue("id", accountId);
            await cmd.ExecuteNonQueryAsync(ct);
        }
        return result;
    }
}
