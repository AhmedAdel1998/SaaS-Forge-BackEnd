using MediatR;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Tenants.DTOs;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Tenants.Queries;

public record ResolveTenantQuery(string Subdomain) : IRequest<Result<TenantDto>>;

public class ResolveTenantQueryHandler(IMasterUnitOfWork masterUow)
    : IRequestHandler<ResolveTenantQuery, Result<TenantDto>>
{
    public async Task<Result<TenantDto>> Handle(ResolveTenantQuery request, CancellationToken cancellationToken)
    {
        var tenant = await masterUow.Tenants.GetBySubdomainAsync(request.Subdomain, cancellationToken);

        if (tenant is null)
            return Result<TenantDto>.Failure("Tenant not found.", 404);

        return Result<TenantDto>.Success(new TenantDto
        {
            Id = tenant.Id,
            Name = tenant.Name,
            Subdomain = tenant.Subdomain,
            AdminEmail = tenant.AdminEmail,
            Status = tenant.Status.ToString(),
            LogoUrl = tenant.LogoUrl,
            CustomDomain = tenant.CustomDomain,
            CreatedAt = tenant.CreatedAt
        });
    }
}
