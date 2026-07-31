using MediatR;
using Microsoft.EntityFrameworkCore;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Roles.DTOs;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Roles.Queries;

public record GetRolesQuery : IRequest<Result<List<RoleDto>>>;

public class GetRolesQueryHandler(ITenantUnitOfWork unitOfWork)
    : IRequestHandler<GetRolesQuery, Result<List<RoleDto>>>
{
    public async Task<Result<List<RoleDto>>> Handle(GetRolesQuery request, CancellationToken cancellationToken)
    {
        var roles = await unitOfWork.Roles.Query()
            .Include(r => r.RolePermissions).ThenInclude(rp => rp.Permission)
            .Where(r => !r.IsDeleted)
            .Select(r => new RoleDto
            {
                Id = r.Id,
                Name = r.Name,
                Description = r.Description,
                IsSystemRole = r.IsSystemRole,
                Permissions = r.RolePermissions.Select(rp => rp.Permission.Key).ToList()
            })
            .ToListAsync(cancellationToken);

        return Result<List<RoleDto>>.Success(roles);
    }
}
