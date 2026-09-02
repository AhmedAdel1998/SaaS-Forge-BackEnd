using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using SaaSForge.Application.Features.Auth.Commands;

namespace SaaSForge.Api.Controllers;

public class AuthController : BaseApiController
{
    /// <summary>
    /// Authenticate with email and password
    /// </summary>
    [HttpPost("login")]
    [EnableRateLimiting("auth")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var result = await Mediator.Send(new LoginCommand(request.Email, request.Password, IpAddress));
        return HandleResult(result);
    }

    /// <summary>
    /// Register a new user account
    /// </summary>
    [HttpPost("register")]
    [EnableRateLimiting("auth")]
    [AllowAnonymous]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        var result = await Mediator.Send(new RegisterCommand(
            request.Email, request.Password, request.FirstName, request.LastName, IpAddress));
        return HandleResult(result);
    }

    /// <summary>
    /// Refresh an expired access token
    /// </summary>
    [HttpPost("refresh-token")]
    [EnableRateLimiting("auth")]
    [AllowAnonymous]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequest request)
    {
        var result = await Mediator.Send(new RefreshTokenCommand(request.RefreshToken, IpAddress));
        return HandleResult(result);
    }

    /// <summary>
    /// Revoke a refresh token (logout)
    /// </summary>
    [HttpPost("revoke-token")]
    [Authorize]
    public async Task<IActionResult> RevokeToken([FromBody] RevokeTokenRequest request)
    {
        var result = await Mediator.Send(new RevokeTokenCommand(request.RefreshToken, IpAddress));
        return HandleResult(result);
    }

    /// <summary>
    /// Revoke an access token (blacklist JWT)
    /// </summary>
    [HttpPost("revoke-access-token")]
    [Authorize]
    public async Task<IActionResult> RevokeAccessToken([FromBody] RevokeAccessTokenRequest request)
    {
        var result = await Mediator.Send(new RevokeAccessTokenCommand(request.AccessToken));
        return HandleResult(result);
    }

    /// <summary>
    /// Request a password reset email
    /// </summary>
    [HttpPost("forgot-password")]
    [EnableRateLimiting("auth")]
    [AllowAnonymous]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        var result = await Mediator.Send(new ForgotPasswordCommand(request.Email));
        return HandleResult(result);
    }

    /// <summary>
    /// Reset password using a token
    /// </summary>
    [HttpPost("reset-password")]
    [EnableRateLimiting("auth")]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
    {
        var result = await Mediator.Send(new ResetPasswordCommand(request.Token, request.NewPassword, request.ConfirmPassword));
        return HandleResult(result);
    }

    /// <summary>
    /// Change password for the authenticated user
    /// </summary>
    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        var result = await Mediator.Send(new ChangePasswordCommand(request.CurrentPassword, request.NewPassword, request.ConfirmPassword));
        return HandleResult(result);
    }

    /// <summary>
    /// Send email verification link
    /// </summary>
    [HttpPost("send-verification-email")]
    [Authorize]
    public async Task<IActionResult> SendVerificationEmail()
    {
        var result = await Mediator.Send(new SendVerificationEmailCommand());
        return HandleResult(result);
    }

    /// <summary>
    /// Verify email using a token
    /// </summary>
    [HttpGet("verify-email")]
    [AllowAnonymous]
    public async Task<IActionResult> VerifyEmail([FromQuery] string token)
    {
        var result = await Mediator.Send(new VerifyEmailCommand(token));
        return HandleResult(result);
    }
}

public record LoginRequest(string Email, string Password);
public record RegisterRequest(string Email, string Password, string FirstName, string LastName);
public record RefreshTokenRequest(string RefreshToken);
public record RevokeTokenRequest(string RefreshToken);
public record RevokeAccessTokenRequest(string AccessToken);
public record ForgotPasswordRequest(string Email);
public record ResetPasswordRequest(string Token, string NewPassword, string ConfirmPassword);
public record ChangePasswordRequest(string CurrentPassword, string NewPassword, string ConfirmPassword);
