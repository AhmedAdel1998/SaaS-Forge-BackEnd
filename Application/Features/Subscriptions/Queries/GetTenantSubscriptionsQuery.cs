using MediatR;
using Microsoft.EntityFrameworkCore;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Subscriptions.DTOs;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Subscriptions.Queries;

public record GetTenantSubscriptionsQuery(Guid TenantId) : IRequest<Result<List<SubscriptionDto>>>;

public class GetTenantSubscriptionsQueryHandler(IMasterUnitOfWork masterUow)
    : IRequestHandler<GetTenantSubscriptionsQuery, Result<List<SubscriptionDto>>>
{
    public async Task<Result<List<SubscriptionDto>>> Handle(GetTenantSubscriptionsQuery request, CancellationToken cancellationToken)
    {
        var subscriptions = await masterUow.Subscriptions.Query()
            .Include(s => s.Plan)
            .Where(s => s.TenantId == request.TenantId)
            .OrderByDescending(s => s.CreatedAt)
            .Select(s => new SubscriptionDto
            {
                Id = s.Id,
                TenantId = s.TenantId,
                PlanName = s.Plan.Name,
                Status = s.Status.ToString(),
                BillingCycle = s.BillingCycle.ToString(),
                CurrentPrice = s.CurrentPrice,
                Currency = s.Currency,
                StartDate = s.StartDate,
                EndDate = s.EndDate,
                TrialEndDate = s.TrialEndDate
            })
            .ToListAsync(cancellationToken);

        return Result<List<SubscriptionDto>>.Success(subscriptions);
    }
}
