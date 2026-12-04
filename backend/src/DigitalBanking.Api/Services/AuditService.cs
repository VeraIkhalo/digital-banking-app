using System.Text.Json;
using DigitalBanking.Api.Data;
using DigitalBanking.Api.Entities;

namespace DigitalBanking.Api.Services;

public interface IAuditService
{
    /// <summary>
    /// Stage an audit entry on the current DbContext WITHOUT saving. The caller's own
    /// SaveChanges writes it, inside the same database transaction as the business change:
    /// either both are stored or neither is.
    /// </summary>
    void Add(Guid? userId, string action, string entityType, string? entityId, object? details = null);

    /// <summary>Stage and save immediately (for events with no other data change, like a failed login).</summary>
    Task LogAsync(Guid? userId, string action, string entityType, string? entityId, object? details, CancellationToken ct);
}

public class AuditService(AppDbContext db, TimeProvider time, IHttpContextAccessor httpContextAccessor) : IAuditService
{
    public void Add(Guid? userId, string action, string entityType, string? entityId, object? details = null)
    {
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Details = details is null ? null : JsonSerializer.Serialize(details),
            // Behind a reverse proxy, enable ForwardedHeaders middleware so this is the client's IP.
            IpAddress = httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString(),
            CreatedAt = time.GetUtcNow().UtcDateTime
        });
    }

    public async Task LogAsync(Guid? userId, string action, string entityType, string? entityId, object? details, CancellationToken ct)
    {
        Add(userId, action, entityType, entityId, details);
        await db.SaveChangesAsync(ct);
    }
}
