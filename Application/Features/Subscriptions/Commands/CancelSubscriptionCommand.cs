#nullable enable
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Shared.Interfaces;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Subscriptions.Commands;

public record CancelSubscriptionCommand(Guid SubscriptionId, Guid TenantId) : IRequest<Result>;

public class CancelSubscriptionCommandValidator : AbstractValidator<CancelSubscriptionCommand>
{
    public CancelSubscriptionCommandValidator()
    {
        RuleFor(x => x.SubscriptionId).NotEmpty();
        RuleFor(x => x.TenantId).NotEmpty();
    }
}

public class CancelSubscriptionCommandHandler(
    IMasterUnitOfWork masterUow,
    IPaymentService paymentService,
    INotificationService notificationService,
    ICacheInvalidationService cacheInvalidation,
    ILogger<CancelSubscriptionCommandHandler> logger) : IRequestHandler<CancelSubscriptionCommand, Result>
{
    public async Task<Result> Handle(CancelSubscriptionCommand request, CancellationToken cancellationToken)
    {
        var subscription = await masterUow.Subscriptions.GetByIdAsync(request.SubscriptionId, cancellationToken);
        if (subscription is null)
            return Result.Failure("Subscription not found.", 404);

        if (subscription.TenantId != request.TenantId)
            return Result.Failure("Subscription does not belong to this tenant.", 403);

        if (subscription.Status == Domain.Enums.SubscriptionStatus.Cancelled)
            return Result.Failure("Subscription is already cancelled.");

        // Cancel with payment provider if external subscription exists
        if (!string.IsNullOrEmpty(subscription.ExternalSubscriptionId))
        {
            var cancelled = await paymentService.CancelSubscriptionAsync(
                subscription.ExternalSubscriptionId, immediate: false, ct: cancellationToken);

            if (!cancelled)
                return Result.Failure("Failed to cancel subscription with payment provider.");
        }

        subscription.Cancel();

        // Detach the cancelled subscription from the tenant, otherwise the tenant keeps
        // resolving the cancelled plan's limits and feature flags.
        var tenant = await masterUow.Tenants.GetByIdAsync(request.TenantId, cancellationToken);
        if (tenant is not null && tenant.CurrentSubscriptionId == subscription.Id)
        {
            tenant.CurrentSubscriptionId = null;
            tenant.UpdatedAt = DateTime.UtcNow;
        }

        await masterUow.SaveChangesAsync(cancellationToken);

        if (tenant is not null)
        {
            await cacheInvalidation.InvalidateTenantCacheAsync(tenant.Subdomain, cancellationToken);
            await cacheInvalidation.InvalidateFeatureFlagsAsync(tenant.Id, cancellationToken);
        }

        logger.LogInformation("Subscription {SubscriptionId} cancelled for tenant {TenantId}",
            request.SubscriptionId, request.TenantId);

        await notificationService.SendToTenantAsync(
            request.TenantId,
            "Subscription Cancelled",
            "Your subscription has been cancelled.",
            "warning",
            cancellationToken);

        return Result.Success();
    }
}
