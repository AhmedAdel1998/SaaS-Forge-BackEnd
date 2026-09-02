using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using SaaSForge.Infrastructure.Authentication;
using SaaSForge.Shared.Constants;
using SaaSForge.Tests.Support;
using Xunit;

namespace SaaSForge.Tests;

public class TokenServiceTests
{
    private static readonly Guid UserId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TenantId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public void Access_token_carries_identity_tenant_role_and_permission_claims()
    {
        var service = new TokenService(TestJwt.Settings());

        var raw = service.GenerateAccessToken(
            UserId, "user@acme.test", TenantId, "acme",
            ["TenantAdmin"], ["users.view", "users.create"]);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(raw);

        Assert.Equal(UserId.ToString(), jwt.Claims.Single(c => c.Type == "sub").Value);
        Assert.Equal(TenantId.ToString(), jwt.Claims.Single(c => c.Type == AppConstants.ClaimTypes.TenantId).Value);
        Assert.Equal("acme", jwt.Claims.Single(c => c.Type == AppConstants.ClaimTypes.Subdomain).Value);
        Assert.Contains("TenantAdmin", jwt.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value));
        Assert.Equal(
            ["users.view", "users.create"],
            jwt.Claims.Where(c => c.Type == AppConstants.ClaimTypes.Permissions).Select(c => c.Value).ToArray());
        Assert.False(string.IsNullOrWhiteSpace(jwt.Claims.Single(c => c.Type == "jti").Value));
    }

    [Fact]
    public void Access_token_lifetime_follows_configuration_rather_than_a_fixed_15_minutes()
    {
        var service = new TokenService(TestJwt.Settings(accessMinutes: 45, refreshDays: 30));

        Assert.Equal(TimeSpan.FromMinutes(45), service.AccessTokenLifetime);
        Assert.Equal(TimeSpan.FromDays(30), service.RefreshTokenLifetime);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(
            service.GenerateAccessToken(UserId, "user@acme.test", TenantId, "acme", [], []));

        var lifetime = jwt.ValidTo - jwt.ValidFrom;
        Assert.Equal(45, lifetime.TotalMinutes, precision: 0);
    }

    [Fact]
    public void ValidateAccessToken_returns_the_user_and_tenant_for_a_token_we_issued()
    {
        var service = new TokenService(TestJwt.Settings());
        var raw = service.GenerateAccessToken(UserId, "user@acme.test", TenantId, "acme", [], []);

        var result = service.ValidateAccessToken(raw);

        Assert.NotNull(result);
        Assert.Equal(UserId, result!.Value.userId);
        Assert.Equal(TenantId, result.Value.tenantId);
    }

    [Fact]
    public void ValidateAccessToken_rejects_a_tampered_signature()
    {
        var service = new TokenService(TestJwt.Settings());
        var raw = service.GenerateAccessToken(UserId, "user@acme.test", TenantId, "acme", [], []);

        var parts = raw.Split('.');
        var tampered = $"{parts[0]}.{parts[1]}.{new string('A', parts[2].Length)}";

        Assert.Null(service.ValidateAccessToken(tampered));
    }

    [Fact]
    public void ValidateAccessToken_rejects_garbage()
    {
        var service = new TokenService(TestJwt.Settings());
        Assert.Null(service.ValidateAccessToken("not-a-jwt"));
    }

    [Fact]
    public void Refresh_tokens_are_unique_and_high_entropy()
    {
        var service = new TokenService(TestJwt.Settings());
        var tokens = Enumerable.Range(0, 200).Select(_ => service.GenerateRefreshToken()).ToList();

        Assert.Equal(tokens.Count, tokens.Distinct().Count());
        Assert.All(tokens, t => Assert.Equal(64, Convert.FromBase64String(t).Length));
    }
}
