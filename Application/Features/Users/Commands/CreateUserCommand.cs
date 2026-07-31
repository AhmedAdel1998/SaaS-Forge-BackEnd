#nullable enable
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Common.Validators;
using SaaSForge.Application.Features.Users.DTOs;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Domain.Enums;
using SaaSForge.Shared.Interfaces;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Users.Commands;

public record CreateUserCommand(
    string Email,
    string Password,
    string FirstName,
    string LastName,
    string? PhoneNumber,
    List<Guid>? RoleIds) : IRequest<Result<UserDto>>;

public class CreateUserCommandValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).MustBeComplexPassword();
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PhoneNumber).MustBeValidPhoneNumber();
        RuleForEach(x => x.RoleIds).NotEmpty().When(x => x.RoleIds is not null);
    }
}

public class CreateUserCommandHandler(
    ITenantUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    ICurrentTenantService tenantService,
    IAuditLogService auditLogService,
    ILogger<CreateUserCommandHandler> logger) : IRequestHandler<CreateUserCommand, Result<UserDto>>
{
    public async Task<Result<UserDto>> Handle(CreateUserCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Users.EmailExistsAsync(request.Email.ToLowerInvariant(), cancellationToken))
            return Result<UserDto>.Failure("An account with this email already exists.", 409);

        var hashedPassword = passwordHasher.Hash(request.Password);
        var user = User.Create(request.Email, hashedPassword, request.FirstName, request.LastName, tenantService.TenantId!.Value);

        if (!string.IsNullOrWhiteSpace(request.PhoneNumber))
            user.PhoneNumber = request.PhoneNumber;

        if (request.RoleIds is { Count: > 0 })
        {
            foreach (var roleId in request.RoleIds)
            {
                var role = await unitOfWork.Roles.GetByIdAsync(roleId, cancellationToken);
                if (role is not null)
                    user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });
            }
        }
        else
        {
            var defaultRole = await unitOfWork.Roles.GetByNameAsync("User", cancellationToken);
            if (defaultRole is not null)
                user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = defaultRole.Id });
        }

        await unitOfWork.Users.AddAsync(user, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        logger.LogInformation("User created: {UserId} ({Email}) in tenant {TenantId}", user.Id, user.Email, tenantService.TenantId);

        await auditLogService.LogAsync(null, null, AuditAction.Create, "User", user.Id.ToString(),
            newValues: System.Text.Json.JsonSerializer.Serialize(new { user.Email, user.FirstName, user.LastName }), ct: cancellationToken);

        var roles = user.UserRoles.Select(ur => ur.Role?.Name ?? string.Empty).Where(n => !string.IsNullOrEmpty(n)).ToList();

        return Result<UserDto>.Success(new UserDto
        {
            Id = user.Id,
            Email = user.Email,
            FirstName = user.FirstName,
            LastName = user.LastName,
            IsActive = user.IsActive,
            LastLoginAt = user.LastLoginAt,
            CreatedAt = user.CreatedAt,
            Roles = roles
        }, 201);
    }
}
