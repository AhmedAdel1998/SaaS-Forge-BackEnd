using FluentValidation;
using MediatR;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Users.Commands;

public record AssignRoleCommand(Guid UserId, Guid RoleId) : IRequest<Result>;

public class AssignRoleCommandValidator : AbstractValidator<AssignRoleCommand>
{
    public AssignRoleCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.RoleId).NotEmpty();
    }
}

public class AssignRoleCommandHandler(ITenantUnitOfWork unitOfWork)
    : IRequestHandler<AssignRoleCommand, Result>
{
    public async Task<Result> Handle(AssignRoleCommand request, CancellationToken cancellationToken)
    {
        var user = await unitOfWork.Users.GetWithRolesAndPermissionsAsync(request.UserId, cancellationToken);
        if (user is null)
            return Result.Failure("User not found.", 404);

        var role = await unitOfWork.Roles.GetByIdAsync(request.RoleId, cancellationToken);
        if (role is null)
            return Result.Failure("Role not found.", 404);

        if (user.UserRoles.Any(ur => ur.RoleId == request.RoleId))
            return Result.Failure("User already has this role.", 409);

        user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
