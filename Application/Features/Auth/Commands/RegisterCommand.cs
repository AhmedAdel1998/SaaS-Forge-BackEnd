using FluentValidation;
using MediatR;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Auth.DTOs;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Shared.Interfaces;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Auth.Commands;

public record RegisterCommand(
    string Email,
    string Password,
    string FirstName,
    string LastName,
    string IpAddress,
    string? DeviceFingerprint = null) : IRequest<Result<AuthTokensDto>>;

public class RegisterCommandValidator : AbstractValidator<RegisterCommand>
{
    public RegisterCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8)
            .Matches("[A-Z]").WithMessage("Password must contain at least one uppercase letter.")
            .Matches("[a-z]").WithMessage("Password must contain at least one lowercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain at least one digit.")
            .Matches("[^a-zA-Z0-9]").WithMessage("Password must contain at least one special character.");
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
    }
}

public class RegisterCommandHandler(
    ITenantUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    ICurrentTenantService tenantService) : IRequestHandler<RegisterCommand, Result<AuthTokensDto>>
{
    public async Task<Result<AuthTokensDto>> Handle(RegisterCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Users.EmailExistsAsync(request.Email.ToLowerInvariant(), cancellationToken))
            return Result<AuthTokensDto>.Failure("An account with this email already exists.", 409);

        var hashedPassword = passwordHasher.Hash(request.Password);
        var user = User.Create(request.Email, hashedPassword, request.FirstName, request.LastName, tenantService.TenantId!.Value);

        // Assign default User role, loading its permissions so the issued token carries the
        // same claims a subsequent login would produce. Without this the new user holds a
        // token with zero permission claims and is refused by every guarded endpoint.
        var defaultRole = await unitOfWork.Roles.GetWithPermissionsByNameAsync("User", cancellationToken);
        if (defaultRole is not null)
        {
            user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = defaultRole.Id });
        }

        await unitOfWork.Users.AddAsync(user, cancellationToken);

        var refreshTokenValue = tokenService.GenerateRefreshToken();
        var refreshToken = new RefreshToken
        {
            Token = refreshTokenValue,
            UserId = user.Id,
            ExpiresAt = DateTime.UtcNow.Add(tokenService.RefreshTokenLifetime),
            CreatedByIp = request.IpAddress,
            DeviceFingerprint = request.DeviceFingerprint,
            FamilyId = Guid.NewGuid()
        };
        user.RefreshTokens.Add(refreshToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        List<string> roles = defaultRole is not null ? [defaultRole.Name] : [];
        List<string> permissions = defaultRole is not null
            ? defaultRole.RolePermissions.Select(rp => rp.Permission.Key).Distinct().ToList()
            : [];

        var accessToken = tokenService.GenerateAccessToken(
            user.Id, user.Email, tenantService.TenantId!.Value, tenantService.Subdomain!, roles, permissions);

        return Result<AuthTokensDto>.Success(new AuthTokensDto
        {
            AccessToken = accessToken,
            RefreshToken = refreshTokenValue,
            AccessTokenExpires = DateTime.UtcNow.Add(tokenService.AccessTokenLifetime),
            User = new UserInfoDto
            {
                Id = user.Id,
                Email = user.Email,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Roles = roles,
                Permissions = permissions
            }
        });
    }
}
