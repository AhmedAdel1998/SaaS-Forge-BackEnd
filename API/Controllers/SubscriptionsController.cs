using Microsoft.AspNetCore.Authorization;
using SaaSForge.Infrastructure.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaaSForge.Application.Features.Subscriptions.Commands;
using SaaSForge.Application.Features.Subscriptions.Queries;
using SaaSForge.Shared.Interfaces;

namespace SaaSForge.Api.Controllers;

[Authorize]
public class SubscriptionsController : BaseApiController
{
    /// <summary>
    /// Get all available plans
    /// </summary>
    [HttpGet("plans")]
    [AllowAnonymous]
    public async Task<IActionResult> GetPlans()
    {
        var result = await Mediator.Send(new GetPlansQuery());
        return HandleResult(result);
    }

    /// <summary>
    /// Get subscriptions for the current tenant
    /// </summary>
    [HttpGet("tenant/{tenantId:guid}")]
    [HasPermission(Permissions.Subscription.View)]
    public async Task<IActionResult> GetTenantSubscriptions(Guid tenantId)
    {
        var result = await Mediator.Send(new GetTenantSubscriptionsQuery(tenantId));
        return HandleResult(result);
    }

    /// <summary>
    /// Change plan for a tenant
    /// </summary>
    [HttpPost("change-plan")]
    [HasPermission(Permissions.Subscription.Manage)]
    public async Task<IActionResult> ChangePlan([FromBody] ChangePlanCommand command)
    {
        var result = await Mediator.Send(command);
        return HandleResult(result);
    }

    /// <summary>
    /// Cancel a subscription
    /// </summary>
    [HttpPost("{subscriptionId:guid}/cancel")]
    [HasPermission(Permissions.Subscription.Manage)]
    public async Task<IActionResult> CancelSubscription(Guid subscriptionId, [FromBody] CancelSubscriptionRequest request)
    {
        var result = await Mediator.Send(new CancelSubscriptionCommand(subscriptionId, request.TenantId));
        return HandleResult(result);
    }

    /// <summary>
    /// Handle payment provider webhook
    /// </summary>
    [HttpPost("webhook")]
    [AllowAnonymous]
    public async Task<IActionResult> Webhook([FromServices] IPaymentService paymentService)
    {
        using var reader = new StreamReader(HttpContext.Request.Body);
        var payload = await reader.ReadToEndAsync();
        var signature = HttpContext.Request.Headers["Stripe-Signature"].FirstOrDefault() ?? string.Empty;

        var success = await paymentService.HandleWebhookAsync(payload, signature);
        return success ? Ok() : BadRequest();
    }
}

public class CancelSubscriptionRequest
{
    public Guid TenantId { get; set; }
}
