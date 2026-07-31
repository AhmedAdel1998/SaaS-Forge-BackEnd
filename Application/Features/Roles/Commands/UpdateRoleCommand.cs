#nullable enable
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Roles.DTOs;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Shared.Exceptions;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Roles.Commands;

public record UpdateRoleCommand(Guid RoleId, string Name, string? Description, List<Guid> PermissionIds)
    : IRequest<Result<RoleDto>>;

public class UpdateRoleCommandValidator : AbstractValidator<UpdateRoleCommand>
{
    public UpdateRoleCommandValidator()
    {
        RuleFor(x => x.RoleId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PermissionIds).NotNull();
    }
}

public class UpdateRoleCommandHandler(
    ITenantUnitOfWork unitOfWork,
    ICacheInvalidationService cacheInvalidation,
    IAuditLogService auditLogService) : IRequestHandler<UpdateRoleCommand, Result<RoleDto>>
{
    public async Task<Result<RoleDto>> Handle(UpdateRoleCommand request, CancellationToken cancellationToken)
    {
        var role = await unitOfWork.Roles.GetWithPermissionsAsync(request.RoleId, cancellationToken);
        if (role is null)
            return Result<RoleDto>.Failure("Role not found.", 404);

        if (role.IsSystemRole)
            throw new ForbiddenException("System roles cannot be updated.");

        role.Name = request.Name;
        role.Description = request.Description;

        role.RolePermissions.Clear();
        foreach (var permissionId in request.PermissionIds)
        {
            var permission = await unitOfWork.Permissions.GetByIdAsync(permissionId, cancellationToken);
            if (permission is not null)
            {
                var rolePermission = new RolePermission
                {
                    RoleId = role.Id,
                    Role = role,
                    PermissionId = permission.Id,
                    Permission = permission
                };

                await unitOfWork.Roles.AddPermissionAsync(rolePermission, cancellationToken);
            }
        }

        role.UpdatedAt = DateTime.UtcNow;
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await cacheInvalidation.InvalidateRolePermissionsAsync(role.Id, cancellationToken);

        await auditLogService.LogAsync(null, null, Domain.Enums.AuditAction.PermissionChange,
            "Role", role.Id.ToString(), ct: cancellationToken);

        return Result<RoleDto>.Success(new RoleDto
        {
            Id = role.Id,
            Name = role.Name,
            Description = role.Description,
            IsSystemRole = role.IsSystemRole,
            Permissions = role.RolePermissions.Select(rp => rp.Permission.Key).ToList()
        });
    }
}
