using DigitalBanking.Api.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DigitalBanking.Api.Data;

/// <summary>
/// Development-only startup task: apply pending migrations and make sure an Admin exists.
/// Admins can't self-register (register always creates Customers), so the first one is seeded
/// from configuration (appsettings.Development.json or env vars Seed__AdminEmail / Seed__AdminPassword).
/// In production, migrations run as a deliberate deployment step instead (see the deployment notes).
/// </summary>
public static class DbSeeder
{
    public static async Task MigrateAndSeedAsync(IServiceProvider rootServices)
    {
        // DbContext is "scoped" (one per HTTP request). At startup there is no request,
        // so we create a scope manually to resolve it.
        await using var scope = rootServices.CreateAsyncScope();
        var services = scope.ServiceProvider;

        var db = services.GetRequiredService<AppDbContext>();
        var config = services.GetRequiredService<IConfiguration>();
        var hasher = services.GetRequiredService<IPasswordHasher<User>>();
        var time = services.GetRequiredService<TimeProvider>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DbSeeder));

        await db.Database.MigrateAsync();

        var adminEmail = config["Seed:AdminEmail"]?.Trim().ToLowerInvariant();
        var adminPassword = config["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
            return;

        if (await db.Users.AnyAsync(u => u.Email == adminEmail))
            return;

        var admin = new User
        {
            Id = Guid.CreateVersion7(),
            FullName = config["Seed:AdminFullName"] ?? "Administrator",
            Email = adminEmail,
            PasswordHash = string.Empty,
            Role = UserRole.Admin,
            CreatedAt = time.GetUtcNow().UtcDateTime
        };
        admin.PasswordHash = hasher.HashPassword(admin, adminPassword);

        db.Users.Add(admin);
        await db.SaveChangesAsync();
        logger.LogInformation("Seeded admin user {Email}", adminEmail);
    }
}
