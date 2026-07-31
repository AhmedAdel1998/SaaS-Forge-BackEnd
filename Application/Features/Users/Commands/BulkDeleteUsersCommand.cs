#nullable enable
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Users.DTOs;
using SaaSForge.Shared.Constants;
using SaaSForge.Shared.Exceptions;
using SaaSForge.Shared.Interfaces;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Users.Commands;

public record BulkDeleteUsersCommand(List<Guid> UserIds) : IRequest<Result<BulkDeleteResultDto>>;

public class BulkDeleteUsersCommandValidator : AbstractValidator<BulkDeleteUsersCommand>
{
    public BulkDeleteUsersCommandValidator()
    {
        RuleFor(x => x.UserIds).NotEmpty().Must(ids => ids.Count <= 50).WithMessage("Maximum 50 user IDs per request.");
        RuleFor(x => x.UserIds).Must(ids => ids.Distinct().Count() == ids.Count).WithMessage("Duplicate user IDs are not allowed.");
    }
}

public class BulkDeleteUsersCommandHandler(
    ITenantUnitOfWork unitOfWork,
    ICurrentUserService currentUserService,
    ICacheInvalidationService cacheInvalidation,
    IAuditLogService auditLogService,
    ILogger<BulkDeleteUsersCommandHandler> logger) : IRequestHandler<BulkDeleteUsersCommand, Result<BulkDeleteResultDto>>
{
    public async Task<Result<BulkDeleteResultDto>> Handle(BulkDeleteUsersCommand request, CancellationToken cancellationToken)
    {
        if (request.UserIds.Contains(currentUserService.UserId!.Value))
            throw new ConflictException("Cannot delete your own account.");

        var deletedCount = 0;
        var skippedIds = new List<Guid>();

        var users = await unitOfWork.Users.Query()
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .Where(u => request.UserIds.Contains(u.Id) && !u.IsDeleted)
            .ToListAsync(cancellationToken);

        var adminCount = await unitOfWork.Users.Query()
            .Where(u => !u.IsDeleted && u.UserRoles.Any(ur => ur.Role.Name == AppConstants.Roles.TenantAdmin))
            .CountAsync(cancellationToken);

        foreach (var user in users)
        {
            var isAdmin = user.UserRoles.Any(ur => ur.Role.Name == AppConstants.Roles.TenantAdmin);
            if (isAdmin && adminCount <= 1)
            {
                skippedIds.Add(user.Id);
                continue;
            }

            if (isAdmin) adminCount--;

            await unitOfWork.Users.DeleteAsync(user, cancellationToken);
            await unitOfWork.RefreshTokens.RevokeAllByUserAsync(user.Id, "Bulk delete", ct: cancellationToken);
            await cacheInvalidation.InvalidateUserPermissionsAsync(user.Id, cancellationToken);

            await auditLogService.LogAsync(currentUserService.UserId, currentUserService.Email,
                Domain.Enums.AuditAction.Delete, "User", user.Id.ToString(), ct: cancellationToken);

            deletedCount++;
        }

        var notFoundIds = request.UserIds.Except(users.Select(u => u.Id)).ToList();
        skippedIds.AddRange(notFoundIds);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Bulk deleted {DeletedCount} users, skipped {SkippedCount}", deletedCount, skippedIds.Count);

        return Result<BulkDeleteResultDto>.Success(new BulkDeleteResultDto
        {
            DeletedCount = deletedCount,
            SkippedIds = skippedIds
        });
    }
}
