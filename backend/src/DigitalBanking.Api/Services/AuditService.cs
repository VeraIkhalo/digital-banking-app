using System.Text.Json;
using DigitalBanking.Api.Data;
using DigitalBanking.Api.Entities;

namespace DigitalBanking.Api.Services;

public interface IAuditService
{
    void Add(Guid? userId, string action, string entityType, string? entityId, object? details = null);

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
