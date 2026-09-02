namespace SaaSForge.Application.Common.Interfaces;

public interface ITokenService
{
    /// <summary>Configured lifetime of an access token. Handlers must report this to clients
    /// instead of assuming a fixed value.</summary>
    TimeSpan AccessTokenLifetime { get; }

    /// <summary>Configured lifetime of a refresh token.</summary>
    TimeSpan RefreshTokenLifetime { get; }

    string GenerateAccessToken(Guid userId, string email, Guid tenantId, string subdomain, List<string> roles, List<string> permissions);
    string GenerateRefreshToken();
    (Guid userId, Guid tenantId)? ValidateAccessToken(string token);
}
