using Microsoft.AspNetCore.Authorization;
using SaaSForge.Infrastructure.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaaSForge.Application.Features.Roles.Commands;
using SaaSForge.Application.Features.Roles.Queries;

namespace SaaSForge.Api.Controllers;

[Authorize]
public class RolesController : BaseApiController
{
    /// <summary>
    /// Get all roles with permissions
    /// </summary>
    [HttpGet]
    [HasPermission(Permissions.Roles.View)]
    public async Task<IActionResult> GetRoles()
    {
        var result = await Mediator.Send(new GetRolesQuery());
        return HandleResult(result);
    }

    /// <summary>
    /// Get role by ID with permissions
    /// </summary>
    [HttpGet("{roleId:guid}")]
    [HasPermission(Permissions.Roles.View)]
    public async Task<IActionResult> GetRole(Guid roleId)
    {
        var result = await Mediator.Send(new GetRoleByIdQuery(roleId));
        return HandleResult(result);
    }

    /// <summary>
    /// Create a new role with permissions
    /// </summary>
    [HttpPost]
    [HasPermission(Permissions.Roles.Manage)]
    public async Task<IActionResult> Create([FromBody] CreateRoleRequest request)
    {
        var result = await Mediator.Send(new CreateRoleCommand(request.Name, request.Description, request.PermissionIds));
        return HandleResult(result);
    }

    /// <summary>
    /// Update a role and its permissions
    /// </summary>
    [HttpPut("{roleId:guid}")]
    [HasPermission(Permissions.Roles.Manage)]
    public async Task<IActionResult> Update(Guid roleId, [FromBody] UpdateRoleRequest request)
    {
        var result = await Mediator.Send(new UpdateRoleCommand(roleId, request.Name, request.Description, request.PermissionIds));
        return HandleResult(result);
    }

    /// <summary>
    /// Delete a role
    /// </summary>
    [HttpDelete("{roleId:guid}")]
    [HasPermission(Permissions.Roles.Manage)]
    public async Task<IActionResult> Delete(Guid roleId)
    {
        var result = await Mediator.Send(new DeleteRoleCommand(roleId));
        return HandleResult(result);
    }
}

public record CreateRoleRequest(string Name, string? Description, List<Guid> PermissionIds);
public record UpdateRoleRequest(string Name, string? Description, List<Guid> PermissionIds);
