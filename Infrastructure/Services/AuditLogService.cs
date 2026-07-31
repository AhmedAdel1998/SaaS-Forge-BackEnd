#nullable enable
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Domain.Enums;
using SaaSForge.Persistence.Contexts;
using SaaSForge.Shared.Interfaces;

namespace SaaSForge.Infrastructure.Services;

public class AuditLogService : IAuditLogService
{
    private readonly TenantDbContext _dbContext;
    private readonly ICurrentTenantService _currentTenantService;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<AuditLogService> _logger;

    public AuditLogService(
        TenantDbContext dbContext,
        ICurrentTenantService currentTenantService,
        IHttpContextAccessor httpContextAccessor,
        ILogger<AuditLogService> logger)
    {
        _dbContext = dbContext;
        _currentTenantService = currentTenantService;
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    public async Task LogAsync(Guid? userId, string? userEmail, AuditAction action, string entityType,
        string? entityId = null, string? oldValues = null, string? newValues = null,
        string? ipAddress = null, CancellationToken ct = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_currentTenantService.ConnectionString))
            {
                _logger.LogDebug("Skipping audit log for {Action} on {EntityType}; no tenant database is configured for this request.",
                    action, entityType);
                return;
            }

            var httpContext = _httpContextAccessor.HttpContext;
            var resolvedIp = ipAddress ?? httpContext?.Connection.RemoteIpAddress?.ToString();
            var userAgent = httpContext?.Request.Headers.UserAgent.ToString();

            var log = new AuditLog
            {
                UserId = userId,
                UserEmail = userEmail,
                Action = action,
                EntityType = entityType,
                EntityId = entityId,
                OldValues = oldValues,
                NewValues = newValues,
                IpAddress = resolvedIp,
                UserAgent = userAgent
            };

            _dbContext.AuditLogs.Add(log);
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("No database provider has been configured", StringComparison.Ordinal))
        {
            _logger.LogWarning("Skipped audit log for {Action} on {EntityType}; tenant database provider was not available.",
                action, entityType);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to write audit log for {Action} on {EntityType}", action, entityType);
        }
    }
}
