#nullable enable
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Shared.Exceptions;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Roles.Commands;

public record DeleteRoleCommand(Guid RoleId) : IRequest<Result>;

public class DeleteRoleCommandValidator : AbstractValidator<DeleteRoleCommand>
{
    public DeleteRoleCommandValidator()
    {
        RuleFor(x => x.RoleId).NotEmpty();
    }
}

public class DeleteRoleCommandHandler(
    ITenantUnitOfWork unitOfWork,
    IAuditLogService auditLogService) : IRequestHandler<DeleteRoleCommand, Result>
{
    public async Task<Result> Handle(DeleteRoleCommand request, CancellationToken cancellationToken)
    {
        var role = await unitOfWork.Roles.GetWithPermissionsAsync(request.RoleId, cancellationToken);
        if (role is null)
            return Result.Failure("Role not found.", 404);

        if (role.IsSystemRole)
            throw new ForbiddenException("System roles cannot be deleted.");

        var usersWithRole = await unitOfWork.Users.Query()
            .Where(u => !u.IsDeleted && u.UserRoles.Any(ur => ur.RoleId == request.RoleId))
            .CountAsync(cancellationToken);

        if (usersWithRole > 0)
            throw new ConflictException($"{usersWithRole} users still have this role.");

        await unitOfWork.Roles.DeleteAsync(role, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditLogService.LogAsync(null, null, Domain.Enums.AuditAction.PermissionChange,
            "Role", role.Id.ToString(), ct: cancellationToken);

        return Result.Success();
    }
}
