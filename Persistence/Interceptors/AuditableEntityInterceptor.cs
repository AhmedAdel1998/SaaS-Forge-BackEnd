using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SaaSForge.Domain.Common;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Domain.Enums;
using SaaSForge.Shared.Interfaces;

namespace SaaSForge.Persistence.Interceptors;

public class AuditableEntityInterceptor : SaveChangesInterceptor
{
    private readonly ICurrentUserService _currentUserService;

    public AuditableEntityInterceptor(ICurrentUserService currentUserService)
    {
        _currentUserService = currentUserService;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is null)
            return await base.SavingChangesAsync(eventData, result, cancellationToken);

        var entries = eventData.Context.ChangeTracker.Entries<BaseEntity>();
        var auditLogs = new List<AuditLog>();

        foreach (var entry in entries)
        {
            if (entry.State == EntityState.Detached || entry.State == EntityState.Unchanged)
                continue;

            entry.Entity.UpdatedAt = entry.State == EntityState.Added
                ? entry.Entity.CreatedAt
                : DateTime.UtcNow;

            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedBy = _currentUserService.Email;
            }
            else
            {
                entry.Entity.UpdatedBy = _currentUserService.Email;
            }

            // Create audit log entry
            var auditLog = new AuditLog
            {
                UserId = _currentUserService.UserId,
                UserEmail = _currentUserService.Email,
                EntityType = entry.Entity.GetType().Name,
                EntityId = entry.Entity.Id.ToString(),
                Action = entry.State switch
                {
                    EntityState.Added => AuditAction.Create,
                    EntityState.Modified => AuditAction.Update,
                    EntityState.Deleted => AuditAction.Delete,
                    _ => AuditAction.Update
                }
            };

            if (entry.State == EntityState.Modified)
            {
                var oldValues = new Dictionary<string, object?>();
                var newValues = new Dictionary<string, object?>();

                foreach (var property in entry.Properties.Where(p => p.IsModified))
                {
                    oldValues[property.Metadata.Name] = property.OriginalValue;
                    newValues[property.Metadata.Name] = property.CurrentValue;
                }

                auditLog.OldValues = JsonSerializer.Serialize(oldValues);
                auditLog.NewValues = JsonSerializer.Serialize(newValues);
            }
            else if (entry.State == EntityState.Added)
            {
                var newValues = entry.Properties.ToDictionary(p => p.Metadata.Name, p => p.CurrentValue);
                auditLog.NewValues = JsonSerializer.Serialize(newValues);
            }

            auditLogs.Add(auditLog);
        }

        if (auditLogs.Count > 0)
        {
            eventData.Context.Set<AuditLog>().AddRange(auditLogs);
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}
