using Microsoft.AspNetCore.Authorization;
using SaaSForge.Infrastructure.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaaSForge.Application.Features.Tenants.Commands;
using SaaSForge.Application.Features.Tenants.Queries;

namespace SaaSForge.Api.Controllers;

public class TenantsController : BaseApiController
{
    /// <summary>
    /// Resolve tenant by subdomain
    /// </summary>
    [HttpGet("resolve")]
    [AllowAnonymous]
    public async Task<IActionResult> Resolve([FromQuery] string subdomain)
    {
        var result = await Mediator.Send(new ResolveTenantQuery(subdomain));
        return HandleResult(result);
    }

    /// <summary>
    /// Register a new tenant with admin user
    /// </summary>
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Create([FromBody] CreateTenantRequest request)
    {
        var result = await Mediator.Send(new CreateTenantCommand(
            request.Name, request.Subdomain, request.AdminEmail,
            request.AdminPassword, request.AdminFirstName, request.AdminLastName,
            request.PlanId, IpAddress));
        return HandleResult(result);
    }

    /// <summary>
    /// Get tenant details by ID
    /// </summary>
    [HttpGet("{id:guid}")]
    [HasPermission(Permissions.Settings.View)]
    public async Task<IActionResult> GetById(Guid id)
    {
        var result = await Mediator.Send(new GetTenantByIdQuery(id));
        return HandleResult(result);
    }
}

public record CreateTenantRequest(
    string Name,
    string Subdomain,
    string AdminEmail,
    string AdminPassword,
    string AdminFirstName,
    string AdminLastName,
    Guid PlanId);
