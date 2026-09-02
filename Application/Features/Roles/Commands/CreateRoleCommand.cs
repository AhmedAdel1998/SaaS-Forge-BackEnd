using FluentValidation;
using MediatR;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Roles.DTOs;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Roles.Commands;

public record CreateRoleCommand(string Name, string? Description, List<Guid> PermissionIds)
    : IRequest<Result<RoleDto>>;

public class CreateRoleCommandValidator : AbstractValidator<CreateRoleCommand>
{
    public CreateRoleCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
    }
}

public class CreateRoleCommandHandler(ITenantUnitOfWork unitOfWork)
    : IRequestHandler<CreateRoleCommand, Result<RoleDto>>
{
    public async Task<Result<RoleDto>> Handle(CreateRoleCommand request, CancellationToken cancellationToken)
    {
        // Checks soft-deleted roles too: they still hold the unique index on Name, so skipping
        // them turns a legitimate 409 into a 500 from the database.
        if (await unitOfWork.Roles.NameExistsAsync(request.Name, ct: cancellationToken))
            return Result<RoleDto>.Failure("Role name already exists.", 409);

        var role = new Role
        {
            Name = request.Name,
            Description = request.Description,
            IsSystemRole = false
        };

        var permissionKeys = new List<string>();
        foreach (var permissionId in request.PermissionIds.Distinct())
        {
            var permission = await unitOfWork.Permissions.GetByIdAsync(permissionId, cancellationToken);
            if (permission is null)
                return Result<RoleDto>.Failure($"Permission '{permissionId}' does not exist.", 400);

            role.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = permission.Id });
            permissionKeys.Add(permission.Key);
        }

        await unitOfWork.Roles.AddAsync(role, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<RoleDto>.Success(new RoleDto
        {
            Id = role.Id,
            Name = role.Name,
            Description = role.Description,
            IsSystemRole = role.IsSystemRole,
            Permissions = permissionKeys
        }, 201);
    }
}
