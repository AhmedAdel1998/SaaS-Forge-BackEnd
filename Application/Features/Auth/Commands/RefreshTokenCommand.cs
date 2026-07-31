using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Auth.DTOs;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Shared.Interfaces;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Auth.Commands;

public record RefreshTokenCommand(string RefreshToken, string IpAddress) : IRequest<Result<AuthTokensDto>>;

public class RefreshTokenCommandValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenCommandValidator()
    {
        RuleFor(x => x.RefreshToken).NotEmpty();
    }
}

public class RefreshTokenCommandHandler(
    ITenantUnitOfWork unitOfWork,
    ITokenService tokenService,
    ICurrentTenantService tenantService) : IRequestHandler<RefreshTokenCommand, Result<AuthTokensDto>>
{
    public async Task<Result<AuthTokensDto>> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        var users = unitOfWork.Users.Query();
        var user = await users
            .Include(u => u.RefreshTokens)
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role).ThenInclude(r => r.RolePermissions).ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(u => u.RefreshTokens.Any(rt => rt.Token == request.RefreshToken), cancellationToken);

        if (user is null)
            return Result<AuthTokensDto>.Failure("Invalid refresh token.", 401);

        var existingToken = user.RefreshTokens.Single(rt => rt.Token == request.RefreshToken);

        if (!existingToken.IsActive)
        {
            // Revoke all descendant tokens if a revoked token is reused (rotation detection)
            RevokeDescendantTokens(existingToken, user, request.IpAddress, "Attempted reuse of revoked ancestor token");
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result<AuthTokensDto>.Failure("Token has been revoked. All tokens invalidated for security.", 401);
        }

        // Rotate: revoke old, create new
        var newRefreshTokenValue = tokenService.GenerateRefreshToken();
        existingToken.RevokedAt = DateTime.UtcNow;
        existingToken.RevokedByIp = request.IpAddress;
        existingToken.ReplacedByToken = newRefreshTokenValue;
        existingToken.RevokedReason = "Rotated";

        var newRefreshToken = new RefreshToken
        {
            Token = newRefreshTokenValue,
            UserId = user.Id,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            CreatedByIp = request.IpAddress
        };
        user.RefreshTokens.Add(newRefreshToken);

        // Remove old expired tokens
        var expiredTokens = user.RefreshTokens.Where(rt => !rt.IsActive && rt.CreatedAt.AddDays(2) <= DateTime.UtcNow).ToList();
        foreach (var expired in expiredTokens)
            user.RefreshTokens.Remove(expired);

        var roles = user.UserRoles.Select(ur => ur.Role.Name).ToList();
        var permissions = user.UserRoles
            .SelectMany(ur => ur.Role.RolePermissions)
            .Select(rp => rp.Permission.Key)
            .Distinct()
            .ToList();

        var accessToken = tokenService.GenerateAccessToken(
            user.Id, user.Email, tenantService.TenantId!.Value, tenantService.Subdomain!, roles, permissions);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<AuthTokensDto>.Success(new AuthTokensDto
        {
            AccessToken = accessToken,
            RefreshToken = newRefreshTokenValue,
            AccessTokenExpires = DateTime.UtcNow.AddMinutes(15),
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

    private static void RevokeDescendantTokens(RefreshToken token, User user, string ipAddress, string reason)
    {
        if (!string.IsNullOrEmpty(token.ReplacedByToken))
        {
            var child = user.RefreshTokens.SingleOrDefault(rt => rt.Token == token.ReplacedByToken);
            if (child is not null)
            {
                if (child.IsActive)
                {
                    child.RevokedAt = DateTime.UtcNow;
                    child.RevokedByIp = ipAddress;
                    child.RevokedReason = reason;
                }
                RevokeDescendantTokens(child, user, ipAddress, reason);
            }
        }
    }
}
