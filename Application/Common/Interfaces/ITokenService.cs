namespace SaaSForge.Application.Common.Interfaces;

public interface ITokenService
{
    string GenerateAccessToken(Guid userId, string email, Guid tenantId, string subdomain, List<string> roles, List<string> permissions);
    string GenerateRefreshToken();
    (Guid userId, Guid tenantId)? ValidateAccessToken(string token);
}
