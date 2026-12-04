using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace DigitalBanking.Tests.Infrastructure;

public sealed class FailOnSaveInterceptor : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
        => throw new InvalidOperationException("Simulated failure during save");
}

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
