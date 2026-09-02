#nullable enable
using System.IdentityModel.Tokens.Jwt;
using MediatR;
using Microsoft.Extensions.Logging;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Shared.Constants;
using SaaSForge.Shared.Interfaces;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Auth.Commands;

public record RevokeAccessTokenCommand(string AccessToken) : IRequest<Result>;

public class RevokeAccessTokenCommandHandler(
    ICacheService cacheService,
    ITokenService tokenService,
    ICurrentUserService currentUserService,
    ILogger<RevokeAccessTokenCommandHandler> logger) : IRequestHandler<RevokeAccessTokenCommand, Result>
{
    public async Task<Result> Handle(RevokeAccessTokenCommand request, CancellationToken cancellationToken)
    {
        var handler = new JwtSecurityTokenHandler();
        if (string.IsNullOrWhiteSpace(request.AccessToken) || !handler.CanReadToken(request.AccessToken))
            return Result.Failure("Invalid token.", 400);

        // Verify the signature before trusting anything inside. Previously the token was merely
        // decoded, so any caller could blacklist an arbitrary JTI — including someone else's.
        var validated = tokenService.ValidateAccessToken(request.AccessToken);
        if (validated is null)
            return Result.Failure("Invalid token.", 400);

        if (currentUserService.UserId is null || validated.Value.userId != currentUserService.UserId.Value)
        {
            logger.LogWarning("Rejected attempt to revoke an access token belonging to another user.");
            return Result.Failure("Token does not belong to the current user.", 403);
        }

        var jwt = handler.ReadJwtToken(request.AccessToken);
        var jti = jwt.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Jti)?.Value;

        if (string.IsNullOrEmpty(jti))
            return Result.Failure("Token does not contain a JTI claim.", 400);

        // jwt.ValidTo is UTC; a token already past expiry needs no blacklist entry.
        var remainingLifetime = jwt.ValidTo - DateTime.UtcNow;
        if (remainingLifetime <= TimeSpan.Zero)
            return Result.Success();

        await cacheService.SetAsync(
            AppConstants.CacheKeys.JwtBlacklist(jti), true, remainingLifetime, cancellationToken);

        logger.LogInformation("Access token revoked for user {UserId}", validated.Value.userId);

        return Result.Success();
    }
}
