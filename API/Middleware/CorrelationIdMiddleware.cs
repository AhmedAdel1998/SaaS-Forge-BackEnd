#nullable enable
using System.Diagnostics;
using SaaSForge.Shared.Constants;

namespace SaaSForge.Api.Middleware;

public class CorrelationIdMiddleware
{
    private readonly RequestDelegate _next;

    public CorrelationIdMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers[AppConstants.Headers.CorrelationId].FirstOrDefault()
            ?? Guid.NewGuid().ToString();

        var requestId = Activity.Current?.Id ?? context.TraceIdentifier;

        context.Items["CorrelationId"] = correlationId;
        context.Items["RequestId"] = requestId;

        context.Response.OnStarting(() =>
        {
            context.Response.Headers.Append(AppConstants.Headers.CorrelationId, correlationId);
            context.Response.Headers.Append(AppConstants.Headers.RequestId, requestId);
            return Task.CompletedTask;
        });

        using (Serilog.Context.LogContext.PushProperty("CorrelationId", correlationId))
        using (Serilog.Context.LogContext.PushProperty("RequestId", requestId))
        {
            await _next(context);
        }
    }
}
