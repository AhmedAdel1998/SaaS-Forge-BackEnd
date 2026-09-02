using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Auth.DTOs;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Shared.Interfaces;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Auth.Commands;

public record RefreshTokenCommand(string RefreshToken, string IpAddress, string? DeviceFingerprint = null)
    : IRequest<Result<AuthTokensDto>>;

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
    ICurrentTenantService tenantService,
    ILogger<RefreshTokenCommandHandler> logger) : IRequestHandler<RefreshTokenCommand, Result<AuthTokensDto>>
{
    public async Task<Result<AuthTokensDto>> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        var user = await unitOfWork.Users.Query()
            .Include(u => u.RefreshTokens)
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role).ThenInclude(r => r.RolePermissions).ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(u => u.RefreshTokens.Any(rt => rt.Token == request.RefreshToken), cancellationToken);

        if (user is null)
            return Result<AuthTokensDto>.Failure("Invalid refresh token.", 401);

        var existingToken = user.RefreshTokens.First(rt => rt.Token == request.RefreshToken);

        if (!user.IsActive || user.IsLockedOut)
        {
            await unitOfWork.RefreshTokens.RevokeAllByUserAsync(
                user.Id, "Account inactive or locked", request.IpAddress, cancellationToken);
            return Result<AuthTokensDto>.Failure("Account is not available.", 403);
        }

        if (!existingToken.IsActive)
        {
            // Replaying a revoked token means the family is compromised: kill every token
            // in that rotation family, not just the descendants we happen to have loaded.
            logger.LogWarning("Refresh token reuse detected for user {UserId} (family {FamilyId})",
                user.Id, existingToken.FamilyId);

            await unitOfWork.RefreshTokens.RevokeByFamilyAsync(
                existingToken.FamilyId, "Attempted reuse of revoked token", request.IpAddress, cancellationToken);

            return Result<AuthTokensDto>.Failure("Token has been revoked. All tokens invalidated for security.", 401);
        }

        // Rotate: revoke the old token and issue a successor inside the same family.
        var newRefreshTokenValue = tokenService.GenerateRefreshToken();
        var now = DateTime.UtcNow;

        existingToken.RevokedAt = now;
        existingToken.RevokedByIp = request.IpAddress;
        existingToken.ReplacedByToken = newRefreshTokenValue;
        existingToken.RevokedReason = "Rotated";

        var newRefreshToken = new RefreshToken
        {
            Token = newRefreshTokenValue,
            UserId = user.Id,
            ExpiresAt = now.Add(tokenService.RefreshTokenLifetime),
            CreatedByIp = request.IpAddress,
            DeviceFingerprint = request.DeviceFingerprint ?? existingToken.DeviceFingerprint,
            // Carrying the family forward is what makes reuse detection work across rotations.
            FamilyId = existingToken.FamilyId
        };
        user.RefreshTokens.Add(newRefreshToken);

        // Prune tokens that are past their useful life. The retention window matches the
        // refresh lifetime so a replayed token is still recognised as reuse, not as unknown.
        var retentionCutoff = now.Subtract(tokenService.RefreshTokenLifetime);
        var staleTokens = user.RefreshTokens
            .Where(rt => rt != newRefreshToken && !rt.IsActive && rt.ExpiresAt <= retentionCutoff)
            .ToList();
        foreach (var stale in staleTokens)
            user.RefreshTokens.Remove(stale);

        var roles = user.UserRoles.Select(ur => ur.Role.Name).Distinct().ToList();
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
