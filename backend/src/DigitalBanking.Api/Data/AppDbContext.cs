using DigitalBanking.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace DigitalBanking.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Picks up every IEntityTypeConfiguration<T> class in this assembly (see Data/Configurations).
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Global convention: every decimal is numeric(18,2). Money must never be float/double.
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        GuardAppendOnly();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        GuardAppendOnly();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>
    /// Application-level enforcement of "ledger entries and audit logs are append-only".
    /// The migration also installs a PostgreSQL trigger that blocks UPDATE/DELETE,
    /// so even raw SQL can't rewrite history.
    /// </summary>
    private void GuardAppendOnly()
    {
        var violation = ChangeTracker.Entries()
            .FirstOrDefault(e => e.Entity is LedgerEntry or AuditLog
                                 && e.State is EntityState.Modified or EntityState.Deleted);
        if (violation is not null)
            throw new InvalidOperationException(
                $"{violation.Entity.GetType().Name} is append-only and cannot be {violation.State.ToString().ToLowerInvariant()}.");
    }
}
