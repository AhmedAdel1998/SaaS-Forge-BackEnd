#nullable enable
using MediatR;
using Microsoft.EntityFrameworkCore;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Permissions.DTOs;
using SaaSForge.Application.Features.Roles.DTOs;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Roles.Queries;

public record GetRoleByIdQuery(Guid RoleId) : IRequest<Result<RoleDetailDto>>;

public class GetRoleByIdQueryHandler(ITenantUnitOfWork unitOfWork)
    : IRequestHandler<GetRoleByIdQuery, Result<RoleDetailDto>>
{
    public async Task<Result<RoleDetailDto>> Handle(GetRoleByIdQuery request, CancellationToken cancellationToken)
    {
        var role = await unitOfWork.Roles.Query()
            .AsNoTracking()
            .Include(r => r.RolePermissions).ThenInclude(rp => rp.Permission)
            .Where(r => r.Id == request.RoleId && !r.IsDeleted)
            .FirstOrDefaultAsync(cancellationToken);

        if (role is null)
            return Result<RoleDetailDto>.Failure("Role not found.", 404);

        return Result<RoleDetailDto>.Success(new RoleDetailDto
        {
            Id = role.Id,
            Name = role.Name,
            Description = role.Description,
            IsSystemRole = role.IsSystemRole,
            Permissions = role.RolePermissions.Select(rp => new PermissionDto
            {
                Id = rp.Permission.Id,
                Key = rp.Permission.Key,
                Name = rp.Permission.Name,
                Description = rp.Permission.Description,
                Level = rp.Permission.Level.ToString(),
                Group = rp.Permission.Group
            }).ToList()
        });
    }
}
