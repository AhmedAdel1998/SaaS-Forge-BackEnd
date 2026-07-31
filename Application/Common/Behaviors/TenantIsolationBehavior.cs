#nullable enable
using MediatR;
using Microsoft.Extensions.Logging;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Shared.Exceptions;
using SaaSForge.Shared.Interfaces;

namespace SaaSForge.Application.Common.Behaviors;

public class TenantIsolationBehavior<TRequest, TResponse>(
    ICurrentTenantService currentTenantService,
    ILogger<TenantIsolationBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var tenantIdProperty = typeof(TRequest).GetProperty("TenantId");
        if (tenantIdProperty is not null && currentTenantService.TenantId.HasValue)
        {
            var requestTenantId = tenantIdProperty.GetValue(request);
            if (requestTenantId is Guid tenantId && tenantId != Guid.Empty && tenantId != currentTenantService.TenantId.Value)
            {
                logger.LogWarning("Tenant isolation violation — Request TenantId: {RequestTenantId}, Current TenantId: {CurrentTenantId}",
                    tenantId, currentTenantService.TenantId.Value);
                throw new ForbiddenException("Cross-tenant access is not allowed.");
            }
        }

        return await next();
    }
}
