#nullable enable
using System.IdentityModel.Tokens.Jwt;
using MediatR;
using Microsoft.Extensions.Logging;
using SaaSForge.Shared.Constants;
using SaaSForge.Shared.Interfaces;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Auth.Commands;

public record RevokeAccessTokenCommand(string AccessToken) : IRequest<Result>;

public class RevokeAccessTokenCommandHandler(
    ICacheService cacheService,
    ILogger<RevokeAccessTokenCommandHandler> logger) : IRequestHandler<RevokeAccessTokenCommand, Result>
{
    public async Task<Result> Handle(RevokeAccessTokenCommand request, CancellationToken cancellationToken)
    {
        var handler = new JwtSecurityTokenHandler();
        if (!handler.CanReadToken(request.AccessToken))
            return Result.Failure("Invalid token.", 400);

        var jwt = handler.ReadJwtToken(request.AccessToken);
        var jti = jwt.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Jti)?.Value;

        if (string.IsNullOrEmpty(jti))
            return Result.Failure("Token does not contain a JTI claim.", 400);

        var expiry = jwt.ValidTo;
        var remainingLifetime = expiry - DateTime.UtcNow;

        if (remainingLifetime <= TimeSpan.Zero)
            return Result.Success(); // Token already expired

        var blacklistKey = AppConstants.CacheKeys.JwtBlacklist(jti);
        await cacheService.SetAsync(blacklistKey, true, remainingLifetime, cancellationToken);

        logger.LogInformation("Access token revoked — JTI: {Jti}", jti);

        return Result.Success();
    }
}
