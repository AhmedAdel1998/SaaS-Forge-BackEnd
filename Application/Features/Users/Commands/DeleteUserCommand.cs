#nullable enable
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Domain.Enums;
using SaaSForge.Shared.Constants;
using SaaSForge.Shared.Exceptions;
using SaaSForge.Shared.Interfaces;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Users.Commands;

public record DeleteUserCommand(Guid UserId) : IRequest<Result>;

public class DeleteUserCommandValidator : AbstractValidator<DeleteUserCommand>
{
    public DeleteUserCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
    }
}

public class DeleteUserCommandHandler(
    ITenantUnitOfWork unitOfWork,
    ICurrentUserService currentUserService,
    ICacheInvalidationService cacheInvalidation,
    IAuditLogService auditLogService,
    ILogger<DeleteUserCommandHandler> logger) : IRequestHandler<DeleteUserCommand, Result>
{
    public async Task<Result> Handle(DeleteUserCommand request, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId == request.UserId)
            throw new ConflictException("Cannot delete your own account.");

        var user = await unitOfWork.Users.GetWithRolesAndPermissionsAsync(request.UserId, cancellationToken);
        if (user is null)
            return Result.Failure("User not found.", 404);

        var isAdmin = user.UserRoles.Any(ur => ur.Role.Name == AppConstants.Roles.TenantAdmin);
        if (isAdmin)
        {
            var adminCount = await unitOfWork.Users.Query()
                .Where(u => !u.IsDeleted && u.UserRoles.Any(ur => ur.Role.Name == AppConstants.Roles.TenantAdmin))
                .CountAsync(cancellationToken);

            if (adminCount <= 1)
                throw new ConflictException("Cannot delete the last admin.");
        }

        await unitOfWork.Users.DeleteAsync(user, cancellationToken);
        await unitOfWork.RefreshTokens.RevokeAllByUserAsync(user.Id, "User deleted", ct: cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await cacheInvalidation.InvalidateUserPermissionsAsync(user.Id, cancellationToken);

        await auditLogService.LogAsync(currentUserService.UserId, currentUserService.Email, AuditAction.Delete,
            "User", user.Id.ToString(), ct: cancellationToken);

        logger.LogInformation("User deleted: {UserId}", request.UserId);

        return Result.Success();
    }
}
