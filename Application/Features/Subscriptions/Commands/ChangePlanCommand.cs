#nullable enable
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Subscriptions.DTOs;
using SaaSForge.Domain.Enums;
using SaaSForge.Shared.Interfaces;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Subscriptions.Commands;

public record ChangePlanCommand(
    Guid TenantId,
    Guid PlanId,
    string BillingCycle) : IRequest<Result<SubscriptionDto>>;

public class ChangePlanCommandValidator : AbstractValidator<ChangePlanCommand>
{
    public ChangePlanCommandValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.PlanId).NotEmpty();
        RuleFor(x => x.BillingCycle).NotEmpty().Must(x => x is "Monthly" or "Yearly")
            .WithMessage("BillingCycle must be 'Monthly' or 'Yearly'.");
    }
}

public class ChangePlanCommandHandler(
    IMasterUnitOfWork masterUow,
    IPaymentService paymentService,
    INotificationService notificationService,
    ICacheInvalidationService cacheInvalidation,
    ILogger<ChangePlanCommandHandler> logger) : IRequestHandler<ChangePlanCommand, Result<SubscriptionDto>>
{
    public async Task<Result<SubscriptionDto>> Handle(ChangePlanCommand request, CancellationToken cancellationToken)
    {
        var plan = await masterUow.Plans.GetByIdAsync(request.PlanId, cancellationToken);
        if (plan is null || !plan.IsActive)
            return Result<SubscriptionDto>.Failure("Plan not found.", 404);

        var tenant = await masterUow.Tenants.GetByIdAsync(request.TenantId, cancellationToken);
        if (tenant is null)
            return Result<SubscriptionDto>.Failure("Tenant not found.", 404);

        var cycle = Enum.Parse<BillingCycle>(request.BillingCycle);
        var price = cycle == BillingCycle.Monthly ? plan.MonthlyPrice : plan.YearlyPrice;

        // Cancel existing active subscription if any
        var existingSub = await masterUow.Subscriptions.GetActiveByTenantAsync(request.TenantId, cancellationToken);
        if (existingSub is not null)
        {
            // Cancel with payment provider if external subscription exists
            if (!string.IsNullOrEmpty(existingSub.ExternalSubscriptionId))
            {
                await paymentService.CancelSubscriptionAsync(existingSub.ExternalSubscriptionId, immediate: true, ct: cancellationToken);
            }
            existingSub.Cancel();
        }

        // Create new subscription
        var subscription = Domain.Entities.Master.Subscription.CreateTrial(request.TenantId, request.PlanId, 0);

        // If plan is free, activate immediately with zero cost
        if (plan.MonthlyPrice == 0 && plan.YearlyPrice == 0)
        {
            subscription.Activate(0, cycle);
        }
        else
        {
            // Create customer in payment provider if needed
            var customerId = existingSub?.ExternalCustomerId;
            if (string.IsNullOrEmpty(customerId))
            {
                var customerResult = await paymentService.CreateCustomerAsync(
                    tenant.AdminEmail, tenant.Name,
                    new Dictionary<string, string> { ["tenantId"] = tenant.Id.ToString() },
                    cancellationToken);

                if (!customerResult.Success)
                    return Result<SubscriptionDto>.Failure(customerResult.Error ?? "Failed to create payment customer.");

                customerId = customerResult.CustomerId;
            }

            // Create subscription with payment provider
            var subResult = await paymentService.CreateSubscriptionAsync(customerId!, plan.Id.ToString(), cancellationToken);
            if (!subResult.Success)
                return Result<SubscriptionDto>.Failure(subResult.Error ?? "Failed to create payment subscription.");

            subscription.ExternalCustomerId = customerId;
            subscription.ExternalSubscriptionId = subResult.SubscriptionId;
            subscription.Activate(price, cycle);
        }

        await masterUow.Subscriptions.AddAsync(subscription, cancellationToken);
        await masterUow.SaveChangesAsync(cancellationToken);

        // Point the tenant at the new subscription and drop the cached tenant record. Without
        // both steps the tenant keeps resolving its old plan's rate limit and feature flags,
        // so the plan change has no observable effect.
        tenant.CurrentSubscriptionId = subscription.Id;
        tenant.UpdatedAt = DateTime.UtcNow;
        await masterUow.SaveChangesAsync(cancellationToken);

        await cacheInvalidation.InvalidateTenantCacheAsync(tenant.Subdomain, cancellationToken);
        await cacheInvalidation.InvalidateFeatureFlagsAsync(tenant.Id, cancellationToken);

        logger.LogInformation("Plan changed for tenant {TenantId}: Plan={PlanId}, Cycle={Cycle}, Price={Price}",
            request.TenantId, request.PlanId, request.BillingCycle, price);

        await notificationService.SendToTenantAsync(
            request.TenantId,
            "Plan Changed",
            $"Your plan has been changed to {plan.Name} ({request.BillingCycle}).",
            "success",
            cancellationToken);

        return Result<SubscriptionDto>.Success(new SubscriptionDto
        {
            Id = subscription.Id,
            TenantId = subscription.TenantId,
            PlanName = plan.Name,
            Status = subscription.Status.ToString(),
            BillingCycle = subscription.BillingCycle.ToString(),
            CurrentPrice = subscription.CurrentPrice,
            Currency = subscription.Currency,
            StartDate = subscription.StartDate,
            EndDate = subscription.EndDate,
            TrialEndDate = subscription.TrialEndDate
        });
    }
}
