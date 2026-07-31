using MediatR;
using Microsoft.EntityFrameworkCore;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Permissions.DTOs;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Permissions.Queries;

public record GetPermissionsQuery : IRequest<Result<List<PermissionDto>>>;

public class GetPermissionsQueryHandler(ITenantUnitOfWork unitOfWork)
    : IRequestHandler<GetPermissionsQuery, Result<List<PermissionDto>>>
{
    public async Task<Result<List<PermissionDto>>> Handle(GetPermissionsQuery request, CancellationToken cancellationToken)
    {
        var permissions = await unitOfWork.Permissions.Query()
            .Where(p => !p.IsDeleted)
            .OrderBy(p => p.Group).ThenBy(p => p.Name)
            .Select(p => new PermissionDto
            {
                Id = p.Id,
                Key = p.Key,
                Name = p.Name,
                Description = p.Description,
                Level = p.Level.ToString(),
                Group = p.Group
            })
            .ToListAsync(cancellationToken);

        return Result<List<PermissionDto>>.Success(permissions);
    }
}
