using System.IdentityModel.Tokens.Jwt;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Auth.Commands;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Infrastructure.Authentication;
using SaaSForge.Shared.Constants;
using SaaSForge.Tests.Support;
using Xunit;

namespace SaaSForge.Tests;

public class AuthFlowTests : IDisposable
{
    private readonly TenantDatabaseFixture _fixture = new();
    private readonly PasswordHasher _hasher = new();
    private readonly TokenService _tokens = new(TestJwt.Settings(accessMinutes: 20, refreshDays: 5));

    private const string Password = "Str0ng!Passw0rd";

    private async Task<Guid> SeedUserAsync(string email, string roleName = "User", bool active = true)
    {
        await using var ctx = _fixture.CreateContext();
        var role = await ctx.Roles.FirstAsync(r => r.Name == roleName);
        var user = User.Create(email, _hasher.Hash(Password), "Test", "User", _fixture.TenantService.TenantId!.Value);
        user.IsActive = active;
        user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });
        ctx.Users.Add(user);
        await ctx.SaveChangesAsync();
        return user.Id;
    }

    private LoginCommandHandler LoginHandler(ITenantUnitOfWork uow)
        => new(uow, _hasher, _tokens, _fixture.TenantService);

    private RefreshTokenCommandHandler RefreshHandler(ITenantUnitOfWork uow)
        => new(uow, _tokens, _fixture.TenantService, NullLogger<RefreshTokenCommandHandler>.Instance);

    private static List<string> PermissionClaims(string accessToken)
        => new JwtSecurityTokenHandler().ReadJwtToken(accessToken).Claims
            .Where(c => c.Type == AppConstants.ClaimTypes.Permissions)
            .Select(c => c.Value)
            .ToList();

    [Fact]
    public async Task Login_issues_tokens_and_reports_the_configured_expiry()
    {
        await SeedUserAsync("login@acme.test");

        await using var ctx = _fixture.CreateContext();
        var uow = _fixture.CreateUnitOfWork(ctx);

        var before = DateTime.UtcNow;
        var result = await LoginHandler(uow).Handle(
            new LoginCommand("login@acme.test", Password, "10.0.0.1"), default);

        Assert.True(result.IsSuccess);

        // The reported expiry used to be hardcoded to 15 minutes regardless of configuration.
        var reported = result.Data!.AccessTokenExpires - before;
        Assert.InRange(reported.TotalMinutes, 19.5, 20.5);

        var stored = await ctx.RefreshTokens.SingleAsync();
        Assert.Equal(result.Data.RefreshToken, stored.Token);
        Assert.InRange((stored.ExpiresAt - before).TotalDays, 4.9, 5.1);
        Assert.NotEqual(Guid.Empty, stored.FamilyId);
    }

    [Fact]
    public async Task Login_grants_the_permissions_of_the_assigned_roles()
    {
        await SeedUserAsync("perm@acme.test", roleName: "TenantAdmin");

        await using var ctx = _fixture.CreateContext();
        var result = await LoginHandler(_fixture.CreateUnitOfWork(ctx)).Handle(
            new LoginCommand("perm@acme.test", Password, "10.0.0.1"), default);

        Assert.True(result.IsSuccess);
        Assert.Contains("users.create", PermissionClaims(result.Data!.AccessToken));
        Assert.Contains("users.create", result.Data.User.Permissions);
    }

    [Fact]
    public async Task A_wrong_password_is_a_401_and_counts_towards_lockout()
    {
        var userId = await SeedUserAsync("brute@acme.test");

        await using var ctx = _fixture.CreateContext();
        var uow = _fixture.CreateUnitOfWork(ctx);

        var result = await LoginHandler(uow).Handle(
            new LoginCommand("brute@acme.test", "WrongPassword!1", "10.0.0.1"), default);

        Assert.False(result.IsSuccess);
        Assert.Equal(401, result.StatusCode);

        await using var verify = _fixture.CreateContext();
        Assert.Equal(1, (await verify.Users.SingleAsync(u => u.Id == userId)).FailedLoginAttempts);
    }

    [Fact]
    public async Task Five_failures_lock_the_account_and_a_correct_password_is_then_refused()
    {
        await SeedUserAsync("lockout@acme.test");

        for (var attempt = 0; attempt < 5; attempt++)
        {
            await using var ctx = _fixture.CreateContext();
            await LoginHandler(_fixture.CreateUnitOfWork(ctx)).Handle(
                new LoginCommand("lockout@acme.test", "WrongPassword!1", "10.0.0.1"), default);
        }

        await using var locked = _fixture.CreateContext();
        var result = await LoginHandler(_fixture.CreateUnitOfWork(locked)).Handle(
            new LoginCommand("lockout@acme.test", Password, "10.0.0.1"), default);

        Assert.False(result.IsSuccess);
        Assert.Equal(423, result.StatusCode);
    }

    [Fact]
    public async Task A_successful_login_clears_the_failure_counter()
    {
        var userId = await SeedUserAsync("recover@acme.test");

        await using (var ctx = _fixture.CreateContext())
        {
            await LoginHandler(_fixture.CreateUnitOfWork(ctx)).Handle(
                new LoginCommand("recover@acme.test", "WrongPassword!1", "10.0.0.1"), default);
        }

        await using (var ctx = _fixture.CreateContext())
        {
            var ok = await LoginHandler(_fixture.CreateUnitOfWork(ctx)).Handle(
                new LoginCommand("recover@acme.test", Password, "10.0.0.1"), default);
            Assert.True(ok.IsSuccess);
        }

        await using var verify = _fixture.CreateContext();
        var user = await verify.Users.SingleAsync(u => u.Id == userId);
        Assert.Equal(0, user.FailedLoginAttempts);
        Assert.NotNull(user.LastLoginAt);
    }

    [Fact]
    public async Task A_deactivated_account_cannot_log_in()
    {
        await SeedUserAsync("inactive@acme.test", active: false);

        await using var ctx = _fixture.CreateContext();
        var result = await LoginHandler(_fixture.CreateUnitOfWork(ctx)).Handle(
            new LoginCommand("inactive@acme.test", Password, "10.0.0.1"), default);

        Assert.False(result.IsSuccess);
        Assert.Equal(403, result.StatusCode);
    }

    [Fact]
    public async Task An_unknown_email_yields_the_same_401_as_a_wrong_password()
    {
        await using var ctx = _fixture.CreateContext();
        var result = await LoginHandler(_fixture.CreateUnitOfWork(ctx)).Handle(
            new LoginCommand("nobody@acme.test", Password, "10.0.0.1"), default);

        Assert.False(result.IsSuccess);
        Assert.Equal(401, result.StatusCode);
        Assert.Equal("Invalid email or password.", result.Error);
    }

    [Fact]
    public async Task Refresh_rotates_the_token_and_keeps_the_family()
    {
        await SeedUserAsync("rotate@acme.test");

        string firstToken;
        Guid familyId;

        await using (var ctx = _fixture.CreateContext())
        {
            var login = await LoginHandler(_fixture.CreateUnitOfWork(ctx)).Handle(
                new LoginCommand("rotate@acme.test", Password, "10.0.0.1"), default);
            firstToken = login.Data!.RefreshToken;
            familyId = (await ctx.RefreshTokens.SingleAsync()).FamilyId;
        }

        await using (var ctx = _fixture.CreateContext())
        {
            var refreshed = await RefreshHandler(_fixture.CreateUnitOfWork(ctx)).Handle(
                new RefreshTokenCommand(firstToken, "10.0.0.2"), default);

            Assert.True(refreshed.IsSuccess);
            Assert.NotEqual(firstToken, refreshed.Data!.RefreshToken);
        }

        await using var verify = _fixture.CreateContext();
        var tokens = await verify.RefreshTokens.ToListAsync();

        Assert.Equal(2, tokens.Count);
        // Carrying the family forward is what makes reuse detection work across rotations.
        Assert.All(tokens, t => Assert.Equal(familyId, t.FamilyId));

        var old = tokens.Single(t => t.Token == firstToken);
        Assert.False(old.IsActive);
        Assert.Equal("Rotated", old.RevokedReason);
        Assert.Equal(tokens.Single(t => t.Token != firstToken).Token, old.ReplacedByToken);
    }

    [Fact]
    public async Task Replaying_a_rotated_token_revokes_the_whole_family()
    {
        await SeedUserAsync("reuse@acme.test");

        string stolenToken;
        string liveToken;

        await using (var ctx = _fixture.CreateContext())
        {
            var login = await LoginHandler(_fixture.CreateUnitOfWork(ctx)).Handle(
                new LoginCommand("reuse@acme.test", Password, "10.0.0.1"), default);
            stolenToken = login.Data!.RefreshToken;
        }

        await using (var ctx = _fixture.CreateContext())
        {
            var refreshed = await RefreshHandler(_fixture.CreateUnitOfWork(ctx)).Handle(
                new RefreshTokenCommand(stolenToken, "10.0.0.2"), default);
            liveToken = refreshed.Data!.RefreshToken;
        }

        await using (var ctx = _fixture.CreateContext())
        {
            var replay = await RefreshHandler(_fixture.CreateUnitOfWork(ctx)).Handle(
                new RefreshTokenCommand(stolenToken, "10.9.9.9"), default);

            Assert.False(replay.IsSuccess);
            Assert.Equal(401, replay.StatusCode);
        }

        // The successor issued to the legitimate client must be dead too.
        await using (var ctx = _fixture.CreateContext())
        {
            var afterCompromise = await RefreshHandler(_fixture.CreateUnitOfWork(ctx)).Handle(
                new RefreshTokenCommand(liveToken, "10.0.0.2"), default);

            Assert.False(afterCompromise.IsSuccess);
        }

        await using var verify = _fixture.CreateContext();
        Assert.All(await verify.RefreshTokens.ToListAsync(), t => Assert.False(t.IsActive));
    }

    [Fact]
    public async Task An_unknown_refresh_token_is_rejected()
    {
        await using var ctx = _fixture.CreateContext();
        var result = await RefreshHandler(_fixture.CreateUnitOfWork(ctx)).Handle(
            new RefreshTokenCommand("not-a-real-token", "10.0.0.1"), default);

        Assert.False(result.IsSuccess);
        Assert.Equal(401, result.StatusCode);
    }

    [Fact]
    public async Task Registration_issues_a_working_refresh_token_and_the_default_roles_permissions()
    {
        await using var ctx = _fixture.CreateContext();
        var uow = _fixture.CreateUnitOfWork(ctx);

        var handler = new RegisterCommandHandler(uow, _hasher, _tokens, _fixture.TenantService);
        var result = await handler.Handle(
            new RegisterCommand("new@acme.test", Password, "New", "User", "10.0.0.1"), default);

        Assert.True(result.IsSuccess);

        // A freshly registered user used to receive a token with no permission claims at all,
        // so every guarded endpoint refused them until they logged in again.
        var claims = PermissionClaims(result.Data!.AccessToken);
        Assert.NotEmpty(claims);
        Assert.Contains("dashboard.view", claims);
        Assert.Equal(claims.OrderBy(c => c), result.Data.User.Permissions.OrderBy(c => c));

        await using var refreshCtx = _fixture.CreateContext();
        var refreshed = await RefreshHandler(_fixture.CreateUnitOfWork(refreshCtx)).Handle(
            new RefreshTokenCommand(result.Data.RefreshToken, "10.0.0.1"), default);

        Assert.True(refreshed.IsSuccess);
    }

    [Fact]
    public async Task Registering_an_existing_email_is_a_conflict_not_a_database_error()
    {
        await SeedUserAsync("dupe@acme.test");

        await using var ctx = _fixture.CreateContext();
        var handler = new RegisterCommandHandler(
            _fixture.CreateUnitOfWork(ctx), _hasher, _tokens, _fixture.TenantService);

        var result = await handler.Handle(
            new RegisterCommand("dupe@acme.test", Password, "Dupe", "User", "10.0.0.1"), default);

        Assert.False(result.IsSuccess);
        Assert.Equal(409, result.StatusCode);
    }

    public void Dispose() => _fixture.Dispose();
}
