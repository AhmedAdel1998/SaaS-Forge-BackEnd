#nullable enable
namespace SaaSForge.Api.Middleware;

public class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var response = context.Response;
            response.Headers.Append("X-Content-Type-Options", "nosniff");
            response.Headers.Append("X-Frame-Options", "DENY");
            response.Headers.Append("X-XSS-Protection", "1; mode=block");
            response.Headers.Append("Referrer-Policy", "strict-origin-when-cross-origin");
            response.Headers.Append("Permissions-Policy", "camera=(), microphone=(), geolocation=()");
            response.Headers.Append("Content-Security-Policy",
                "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: https:; connect-src 'self' wss:;");

            response.Headers.Remove("Server");
            response.Headers.Remove("X-Powered-By");
            response.Headers.Remove("X-AspNet-Version");

            return Task.CompletedTask;
        });

        await _next(context);
    }
}
