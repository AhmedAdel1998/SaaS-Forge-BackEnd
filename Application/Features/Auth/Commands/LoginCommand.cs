using FluentValidation;
using MediatR;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Auth.DTOs;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Shared.Interfaces;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Auth.Commands;

public record LoginCommand(string Email, string Password, string IpAddress, string? DeviceFingerprint = null)
    : IRequest<Result<AuthTokensDto>>;

public class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public class LoginCommandHandler(
    ITenantUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    ICurrentTenantService tenantService) : IRequestHandler<LoginCommand, Result<AuthTokensDto>>
{
    public async Task<Result<AuthTokensDto>> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var user = await unitOfWork.Users.GetByEmailAsync(request.Email.ToLowerInvariant(), cancellationToken);
        if (user is null)
            return Result<AuthTokensDto>.Failure("Invalid email or password.", 401);

        if (user.IsLockedOut)
            return Result<AuthTokensDto>.Failure("Account is temporarily locked. Please try again later.", 423);

        if (!user.IsActive)
            return Result<AuthTokensDto>.Failure("Account is deactivated.", 403);

        if (!passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            user.RecordFailedLogin();
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result<AuthTokensDto>.Failure("Invalid email or password.", 401);
        }

        var userWithRoles = await unitOfWork.Users.GetWithRolesAndPermissionsAsync(user.Id, cancellationToken);
        if (userWithRoles is null)
            return Result<AuthTokensDto>.Failure("Invalid email or password.", 401);

        var roles = userWithRoles.UserRoles.Select(ur => ur.Role.Name).Distinct().ToList();
        var permissions = userWithRoles.UserRoles
            .SelectMany(ur => ur.Role.RolePermissions)
            .Select(rp => rp.Permission.Key)
            .Distinct()
            .ToList();

        var accessToken = tokenService.GenerateAccessToken(
            user.Id, user.Email, tenantService.TenantId!.Value, tenantService.Subdomain!, roles, permissions);
        var refreshTokenValue = tokenService.GenerateRefreshToken();

        var refreshToken = new RefreshToken
        {
            Token = refreshTokenValue,
            UserId = user.Id,
            ExpiresAt = DateTime.UtcNow.Add(tokenService.RefreshTokenLifetime),
            CreatedByIp = request.IpAddress,
            DeviceFingerprint = request.DeviceFingerprint,
            // A fresh login starts a new rotation family.
            FamilyId = Guid.NewGuid()
        };

        await unitOfWork.RefreshTokens.AddAsync(refreshToken, cancellationToken);
        user.RecordLogin(request.IpAddress);
        await unitOfWork.SaveChangesAsync(cancellationToken);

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
