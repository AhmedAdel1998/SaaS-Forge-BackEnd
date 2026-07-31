#nullable enable
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Users.DTOs;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Domain.Events;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Users.Commands;

public record AssignUserRolesCommand(Guid UserId, List<Guid> RoleIds) : IRequest<Result<UserDto>>;

public class AssignUserRolesCommandValidator : AbstractValidator<AssignUserRolesCommand>
{
    public AssignUserRolesCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.RoleIds).NotEmpty().WithMessage("At least one role is required.");
    }
}

public class AssignUserRolesCommandHandler(
    ITenantUnitOfWork unitOfWork,
    ICacheInvalidationService cacheInvalidation,
    IAuditLogService auditLogService,
    ILogger<AssignUserRolesCommandHandler> logger) : IRequestHandler<AssignUserRolesCommand, Result<UserDto>>
{
    public async Task<Result<UserDto>> Handle(AssignUserRolesCommand request, CancellationToken cancellationToken)
    {
        var user = await unitOfWork.Users.GetWithRolesAndPermissionsAsync(request.UserId, cancellationToken);
        if (user is null)
            return Result<UserDto>.Failure("User not found.", 404);

        var validRoles = await unitOfWork.Roles.Query()
            .Where(r => request.RoleIds.Contains(r.Id) && !r.IsDeleted)
            .ToListAsync(cancellationToken);

        if (validRoles.Count != request.RoleIds.Count)
            return Result<UserDto>.Failure("One or more role IDs are invalid.", 400);

        // Remove existing roles
        user.UserRoles.Clear();

        // Assign new roles
        foreach (var role in validRoles)
        {
            user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });
            user.AddDomainEvent(new RoleAssignedEvent(user.Id, role.Id));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cacheInvalidation.InvalidateUserPermissionsAsync(user.Id, cancellationToken);

        await auditLogService.LogAsync(null, null, Domain.Enums.AuditAction.PermissionChange,
            "User", user.Id.ToString(),
            newValues: System.Text.Json.JsonSerializer.Serialize(new { RoleIds = request.RoleIds }),
            ct: cancellationToken);

        logger.LogInformation("Roles assigned to user {UserId}: {RoleIds}", user.Id, string.Join(",", request.RoleIds));

        return Result<UserDto>.Success(new UserDto
        {
            Id = user.Id,
            Email = user.Email,
            FirstName = user.FirstName,
            LastName = user.LastName,
            IsActive = user.IsActive,
            LastLoginAt = user.LastLoginAt,
            CreatedAt = user.CreatedAt,
            Roles = validRoles.Select(r => r.Name).ToList()
        });
    }
}
