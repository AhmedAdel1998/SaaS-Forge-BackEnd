#nullable enable
using System.IdentityModel.Tokens.Jwt;
using SaaSForge.Shared.Constants;
using SaaSForge.Shared.Interfaces;
using SaaSForge.Shared.Models;

namespace SaaSForge.Api.Middleware;

public class JwtBlacklistMiddleware
{
    private readonly RequestDelegate _next;

    public JwtBlacklistMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var jti = context.User.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
            if (!string.IsNullOrEmpty(jti))
            {
                var cacheService = context.RequestServices.GetRequiredService<ICacheService>();
                var blacklistKey = AppConstants.CacheKeys.JwtBlacklist(jti);
                var isBlacklisted = await cacheService.GetAsync<bool?>(blacklistKey);

                if (isBlacklisted == true)
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    context.Response.ContentType = "application/json";
                    await context.Response.WriteAsJsonAsync(ApiResponse<object>.Fail("Token has been revoked."));
                    return;
                }
            }
        }

        await _next(context);
    }
}
