#nullable enable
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

    /// <summary>
    /// Entity types that must never produce an audit row. Auditing AuditLog itself would
    /// double every explicit write, and credential tables would copy live secrets into a
    /// table that is exposed through the audit API.
    /// </summary>
    private static readonly HashSet<string> ExcludedEntityTypes =
    [
        nameof(AuditLog),
        nameof(RefreshToken),
        nameof(PasswordResetToken),
        nameof(EmailVerificationToken)
    ];

    /// <summary>
    /// Property names redacted from audit values regardless of the entity they belong to.
    /// </summary>
    private static readonly HashSet<string> RedactedProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        nameof(User.PasswordHash),
        "Token",
        "TokenHash",
        "RefreshToken",
        "ReplacedByToken",
        "ConnectionString",
        "Secret",
        "Password"
    };

    private const string RedactedMarker = "***REDACTED***";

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

        var canWriteAuditLogs = eventData.Context.Model.FindEntityType(typeof(AuditLog)) is not null;
        var entries = eventData.Context.ChangeTracker.Entries<BaseEntity>().ToList();
        var auditLogs = new List<AuditLog>();

        foreach (var entry in entries)
        {
            if (entry.State is EntityState.Detached or EntityState.Unchanged)
                continue;

            entry.Entity.UpdatedAt = entry.State == EntityState.Added
                ? entry.Entity.CreatedAt
                : DateTime.UtcNow;

            if (entry.State == EntityState.Added)
                entry.Entity.CreatedBy = _currentUserService.Email;
            else
                entry.Entity.UpdatedBy = _currentUserService.Email;

            var entityTypeName = entry.Entity.GetType().Name;
            if (!canWriteAuditLogs || ExcludedEntityTypes.Contains(entityTypeName))
                continue;

            var auditLog = new AuditLog
            {
                UserId = _currentUserService.UserId,
                UserEmail = _currentUserService.Email,
                EntityType = entityTypeName,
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
                var modified = entry.Properties.Where(p => p.IsModified).ToList();

                // Nothing actually changed (e.g. an Update() call on an untouched entity).
                if (modified.Count == 0)
                    continue;

                auditLog.OldValues = Serialize(modified.ToDictionary(
                    p => p.Metadata.Name, p => Redact(p.Metadata.Name, p.OriginalValue)));
                auditLog.NewValues = Serialize(modified.ToDictionary(
                    p => p.Metadata.Name, p => Redact(p.Metadata.Name, p.CurrentValue)));
            }
            else if (entry.State == EntityState.Added)
            {
                auditLog.NewValues = Serialize(entry.Properties.ToDictionary(
                    p => p.Metadata.Name, p => Redact(p.Metadata.Name, p.CurrentValue)));
            }

            auditLogs.Add(auditLog);
        }

        if (auditLogs.Count > 0)
            eventData.Context.Set<AuditLog>().AddRange(auditLogs);

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static object? Redact(string propertyName, object? value)
        => value is not null && RedactedProperties.Contains(propertyName) ? RedactedMarker : value;

    private static string Serialize(Dictionary<string, object?> values)
        => JsonSerializer.Serialize(values);
}
