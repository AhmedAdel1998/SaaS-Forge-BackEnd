#nullable enable
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Shared.Constants;
using SaaSForge.Shared.Exceptions;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Users.Commands;

public record RemoveUserRoleCommand(Guid UserId, Guid RoleId) : IRequest<Result>;

public class RemoveUserRoleCommandValidator : AbstractValidator<RemoveUserRoleCommand>
{
    public RemoveUserRoleCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.RoleId).NotEmpty();
    }
}

public class RemoveUserRoleCommandHandler(
    ITenantUnitOfWork unitOfWork,
    ICacheInvalidationService cacheInvalidation) : IRequestHandler<RemoveUserRoleCommand, Result>
{
    public async Task<Result> Handle(RemoveUserRoleCommand request, CancellationToken cancellationToken)
    {
        var user = await unitOfWork.Users.GetWithRolesAndPermissionsAsync(request.UserId, cancellationToken);
        if (user is null)
            return Result.Failure("User not found.", 404);

        var userRole = user.UserRoles.FirstOrDefault(ur => ur.RoleId == request.RoleId);
        if (userRole is null)
            return Result.Failure("User does not have this role.", 404);

        if (user.UserRoles.Count <= 1)
            throw new ConflictException("User must have at least one role.");

        // Check if removing last TenantAdmin
        if (userRole.Role.Name == AppConstants.Roles.TenantAdmin)
        {
            var adminCount = await unitOfWork.Users.Query()
                .Where(u => !u.IsDeleted && u.UserRoles.Any(ur => ur.Role.Name == AppConstants.Roles.TenantAdmin))
                .CountAsync(cancellationToken);

            if (adminCount <= 1)
                throw new ConflictException("Cannot remove the last admin role.");
        }

        user.UserRoles.Remove(userRole);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cacheInvalidation.InvalidateUserPermissionsAsync(user.Id, cancellationToken);

        return Result.Success();
    }
}
