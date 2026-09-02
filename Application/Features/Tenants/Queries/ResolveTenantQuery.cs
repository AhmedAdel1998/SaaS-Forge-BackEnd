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

        // This endpoint is anonymous — it exists so a sign-in page can look up branding for a
        // subdomain. It deliberately omits AdminEmail, which would otherwise hand out a valid
        // administrator address for any subdomain someone cares to guess.
        return Result<TenantDto>.Success(new TenantDto
        {
            Id = tenant.Id,
            Name = tenant.Name,
            Subdomain = tenant.Subdomain,
            Status = tenant.Status.ToString(),
            LogoUrl = tenant.LogoUrl,
            CustomDomain = tenant.CustomDomain,
            CreatedAt = tenant.CreatedAt
        });
    }
}
