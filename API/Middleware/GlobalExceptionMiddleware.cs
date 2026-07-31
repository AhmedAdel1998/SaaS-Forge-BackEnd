using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SaaSForge.Shared.Constants;
using SaaSForge.Shared.Exceptions;
using SaaSForge.Shared.Models;

namespace SaaSForge.Api.Middleware;

public class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;

    public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            _logger.LogInformation("Request was cancelled by the client");
            context.Response.StatusCode = 499; // Client Closed Request
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var (statusCode, message, errors) = exception switch
        {
            Shared.Exceptions.ValidationException ve => (422, ve.Message, ve.Errors),
            NotFoundException nf => (404, nf.Message, new List<string> { nf.Message }),
            UnauthorizedException ue => (401, ue.Message, new List<string> { ue.Message }),
            ForbiddenException fe => (403, fe.Message, new List<string> { fe.Message }),
            ConflictException ce => (409, ce.Message, new List<string> { ce.Message }),
            TenantResolutionException te => (400, te.Message, new List<string> { te.Message }),
            DbUpdateConcurrencyException => (409, "A concurrency conflict occurred. Please retry.", new List<string> { "The record was modified by another request." }),
            AppException ae => (ae.StatusCode, ae.Message, new List<string> { ae.Message }),
            _ => (500, "An unexpected error occurred.", new List<string> { "An internal server error occurred." })
        };

        var correlationId = context.Items.TryGetValue("CorrelationId", out var cid) ? cid?.ToString() : null;
        var traceId = context.TraceIdentifier;

        if (statusCode == 500)
        {
            _logger.LogError(exception, "Unhandled exception: {Message} | CorrelationId: {CorrelationId} | TraceId: {TraceId}",
                exception.Message, correlationId, traceId);
        }
        else
        {
            _logger.LogWarning("Handled exception ({StatusCode}): {Message} | CorrelationId: {CorrelationId}",
                statusCode, message, correlationId);
        }

        context.Response.ContentType = "application/json";
        context.Response.StatusCode = statusCode;

        var response = new
        {
            success = false,
            error = message,
            errors,
            traceId,
            correlationId
        };

        var json = JsonSerializer.Serialize(response, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        await context.Response.WriteAsync(json);
    }
}
