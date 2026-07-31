#nullable enable
namespace SaaSForge.Application.Common.Interfaces;

public interface IAuditLogService
{
    Task LogAsync(Guid? userId, string? userEmail, Domain.Enums.AuditAction action, string entityType,
        string? entityId = null, string? oldValues = null, string? newValues = null,
        string? ipAddress = null, CancellationToken ct = default);
}
