using DigitalBanking.Api.Common;
using DigitalBanking.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DigitalBanking.Api.Data.Configurations;

public class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.ToTable("Accounts", t =>
        {
            // Defense in depth: even if a code bug skipped the service-level checks,
            // the database itself refuses an invalid account number or an overdraft.
            t.HasCheckConstraint("CK_Accounts_AccountNumber_10Digits", "\"AccountNumber\" ~ '^[0-9]{10}$'");
            t.HasCheckConstraint("CK_Accounts_NoOverdraft", "\"IsSystemAccount\" OR \"Balance\" >= 0");
        });

        builder.HasKey(a => a.Id);
        builder.Property(a => a.AccountNumber).HasMaxLength(10).IsFixedLength().IsRequired();
        builder.HasIndex(a => a.AccountNumber).IsUnique();
        builder.HasIndex(a => a.UserId);

        builder.Property(a => a.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);

        // uint + IsRowVersion() => Npgsql maps this property to PostgreSQL's "xmin" system column.
        builder.Property(a => a.RowVersion).IsRowVersion();

        builder.HasOne(a => a.User)
            .WithMany()
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.Restrict);   // never cascade-delete money

        // The bank's own cash account is reference data: it is inserted by the migration,
        // so it exists in every environment (dev, test, prod) with a well-known id.
        builder.HasData(new Account
        {
            Id = SystemAccounts.CashAccountId,
            UserId = null,
            AccountNumber = SystemAccounts.CashAccountNumber,
            Type = AccountType.Current,
            Balance = 0m,
            Status = AccountStatus.Active,
            IsSystemAccount = true,
            CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        });
    }
}

public class TransactionConfiguration : IEntityTypeConfiguration<Transaction>
{
    public void Configure(EntityTypeBuilder<Transaction> builder)
    {
        builder.ToTable("Transactions", t =>
        {
            t.HasCheckConstraint("CK_Transactions_Amount_Positive", "\"Amount\" > 0");
            t.HasCheckConstraint("CK_Transactions_DifferentAccounts", "\"FromAccountId\" <> \"ToAccountId\"");
        });

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Reference).HasMaxLength(32).IsRequired();
        builder.HasIndex(t => t.Reference).IsUnique();

        // Unique: the database, not application code, is the final guard against double-processing.
        // PostgreSQL allows many NULLs in a unique index, so requests without a key are fine.
        builder.Property(t => t.IdempotencyKey).HasMaxLength(100);
        builder.HasIndex(t => t.IdempotencyKey).IsUnique();
        builder.Property(t => t.RequestHash).HasMaxLength(64);

        builder.Property(t => t.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Narration).HasMaxLength(200);

        // Supports history queries and the daily-limit sum (outgoing transfers per account per day).
        builder.HasIndex(t => new { t.FromAccountId, t.CreatedAt });
        builder.HasIndex(t => new { t.ToAccountId, t.CreatedAt });
        builder.HasIndex(t => t.CreatedAt).HasFilter("\"IsFlagged\" = TRUE").HasDatabaseName("IX_Transactions_Flagged");

        builder.HasOne(t => t.FromAccount).WithMany().HasForeignKey(t => t.FromAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.ToAccount).WithMany().HasForeignKey(t => t.ToAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class LedgerEntryConfiguration : IEntityTypeConfiguration<LedgerEntry>
{
    public void Configure(EntityTypeBuilder<LedgerEntry> builder)
    {
        builder.ToTable("LedgerEntries", t =>
            t.HasCheckConstraint("CK_LedgerEntries_Amount_Positive", "\"Amount\" > 0"));

        builder.HasKey(e => e.Id);
        builder.Property(e => e.EntryType).HasConversion<string>().HasMaxLength(10);
        builder.HasIndex(e => new { e.AccountId, e.CreatedAt });

        builder.HasOne(e => e.Transaction).WithMany(t => t.LedgerEntries)
            .HasForeignKey(e => e.TransactionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.Account).WithMany()
            .HasForeignKey(e => e.AccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Action).HasMaxLength(50).IsRequired();
        builder.Property(a => a.EntityType).HasMaxLength(50).IsRequired();
        builder.Property(a => a.EntityId).HasMaxLength(64);
        builder.Property(a => a.Details).HasColumnType("jsonb");
        builder.Property(a => a.IpAddress).HasMaxLength(45); // max IPv6 text length
        builder.HasIndex(a => a.CreatedAt);
        builder.HasIndex(a => new { a.UserId, a.CreatedAt });
        builder.HasIndex(a => a.Action);
    }
}
