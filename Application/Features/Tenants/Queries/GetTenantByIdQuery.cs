using MediatR;
using Microsoft.EntityFrameworkCore;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Tenants.DTOs;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Tenants.Queries;

public record GetTenantByIdQuery(Guid TenantId) : IRequest<Result<TenantDetailDto>>;

public class GetTenantByIdQueryHandler(IMasterUnitOfWork masterUow)
    : IRequestHandler<GetTenantByIdQuery, Result<TenantDetailDto>>
{
    public async Task<Result<TenantDetailDto>> Handle(GetTenantByIdQuery request, CancellationToken cancellationToken)
    {
        var tenant = await masterUow.Tenants.Query()
            .Include(t => t.CurrentSubscription)
                .ThenInclude(s => s!.Plan)
            .FirstOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken);

        if (tenant is null)
            return Result<TenantDetailDto>.Failure("Tenant not found.", 404);

        var dto = new TenantDetailDto
        {
            Id = tenant.Id,
            Name = tenant.Name,
            Subdomain = tenant.Subdomain,
            AdminEmail = tenant.AdminEmail,
            Status = tenant.Status.ToString(),
            LogoUrl = tenant.LogoUrl,
            CustomDomain = tenant.CustomDomain,
            Timezone = tenant.Timezone,
            Locale = tenant.Locale,
            CreatedAt = tenant.CreatedAt
        };

        if (tenant.CurrentSubscription is not null)
        {
            dto.CurrentSubscription = new SubscriptionSummaryDto
            {
                Id = tenant.CurrentSubscription.Id,
                PlanName = tenant.CurrentSubscription.Plan.Name,
                Status = tenant.CurrentSubscription.Status.ToString(),
                BillingCycle = tenant.CurrentSubscription.BillingCycle.ToString(),
                Price = tenant.CurrentSubscription.CurrentPrice,
                EndDate = tenant.CurrentSubscription.EndDate
            };
        }

        return Result<TenantDetailDto>.Success(dto);
    }
}
