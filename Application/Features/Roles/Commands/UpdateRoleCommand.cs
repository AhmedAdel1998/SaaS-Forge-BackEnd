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

        // Renaming onto an existing (or soft-deleted) name would otherwise surface as a 500
        // from the unique index rather than a 409.
        if (!string.Equals(role.Name, request.Name, StringComparison.Ordinal)
            && await unitOfWork.Roles.NameExistsAsync(request.Name, role.Id, cancellationToken))
        {
            return Result<RoleDto>.Failure("Role name already exists.", 409);
        }

        var requestedIds = request.PermissionIds.Distinct().ToList();
        var permissions = await unitOfWork.Permissions.Query()
            .Where(p => requestedIds.Contains(p.Id))
            .ToListAsync(cancellationToken);

        if (permissions.Count != requestedIds.Count)
            return Result<RoleDto>.Failure("One or more permission IDs are invalid.", 400);

        role.Name = request.Name;
        role.Description = request.Description;

        // Diff instead of clear-and-re-add: deleting then re-inserting the same
        // (RoleId, PermissionId) pair in one SaveChanges can trip the unique index.
        var desiredIds = permissions.Select(p => p.Id).ToHashSet();

        foreach (var existing in role.RolePermissions.Where(rp => !desiredIds.Contains(rp.PermissionId)).ToList())
            role.RolePermissions.Remove(existing);

        var currentIds = role.RolePermissions.Select(rp => rp.PermissionId).ToHashSet();
        foreach (var permission in permissions.Where(p => !currentIds.Contains(p.Id)))
        {
            role.RolePermissions.Add(new RolePermission
            {
                RoleId = role.Id,
                PermissionId = permission.Id
            });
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
            Permissions = permissions.Select(p => p.Key).ToList()
        });
    }
}
