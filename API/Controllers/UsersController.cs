using Microsoft.AspNetCore.Authorization;
using SaaSForge.Infrastructure.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaaSForge.Application.Features.Users.Commands;
using SaaSForge.Application.Features.Users.Queries;

namespace SaaSForge.Api.Controllers;

[Authorize]
public class UsersController : BaseApiController
{
    /// <summary>
    /// Get paginated list of users
    /// </summary>
    [HttpGet]
    [HasPermission(Permissions.Users.View)]
    public async Task<IActionResult> GetUsers([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10, [FromQuery] string? search = null)
    {
        var result = await Mediator.Send(new GetUsersQuery(pageNumber, pageSize, search));
        return HandleResult(result);
    }

    /// <summary>
    /// Get user by ID
    /// </summary>
    [HttpGet("{userId:guid}")]
    [HasPermission(Permissions.Users.View)]
    public async Task<IActionResult> GetUser(Guid userId)
    {
        var result = await Mediator.Send(new GetUserByIdQuery(userId));
        return HandleResult(result);
    }

    /// <summary>
    /// Create a new user
    /// </summary>
    [HttpPost]
    [HasPermission(Permissions.Users.Create)]
    public async Task<IActionResult> Create([FromBody] CreateUserRequest request)
    {
        var result = await Mediator.Send(new CreateUserCommand(
            request.Email, request.Password, request.FirstName, request.LastName, request.PhoneNumber, request.RoleIds));
        return HandleResult(result);
    }

    /// <summary>
    /// Update a user
    /// </summary>
    [HttpPut("{userId:guid}")]
    [HasPermission(Permissions.Users.Edit)]
    public async Task<IActionResult> Update(Guid userId, [FromBody] UpdateUserRequest request)
    {
        var result = await Mediator.Send(new UpdateUserCommand(
            userId, request.FirstName, request.LastName, request.PhoneNumber, request.IsActive, request.AvatarUrl));
        return HandleResult(result);
    }

    /// <summary>
    /// Delete a user (soft delete)
    /// </summary>
    [HttpDelete("{userId:guid}")]
    [HasPermission(Permissions.Users.Delete)]
    public async Task<IActionResult> Delete(Guid userId)
    {
        var result = await Mediator.Send(new DeleteUserCommand(userId));
        return HandleResult(result);
    }

    /// <summary>
    /// Bulk delete users
    /// </summary>
    [HttpDelete("bulk")]
    [HasPermission(Permissions.Users.Delete)]
    public async Task<IActionResult> BulkDelete([FromBody] BulkDeleteUsersRequest request)
    {
        var result = await Mediator.Send(new BulkDeleteUsersCommand(request.UserIds));
        return HandleResult(result);
    }

    /// <summary>
    /// Replace all roles for a user
    /// </summary>
    [HttpPut("{userId:guid}/roles")]
    [HasPermission(Permissions.Roles.Manage)]
    public async Task<IActionResult> AssignRoles(Guid userId, [FromBody] AssignRolesRequest request)
    {
        var result = await Mediator.Send(new AssignUserRolesCommand(userId, request.RoleIds));
        return HandleResult(result);
    }

    /// <summary>
    /// Assign a role to a user
    /// </summary>
    [HttpPost("{userId:guid}/roles/{roleId:guid}")]
    [HasPermission(Permissions.Roles.Manage)]
    public async Task<IActionResult> AssignRole(Guid userId, Guid roleId)
    {
        var result = await Mediator.Send(new AssignRoleCommand(userId, roleId));
        return HandleResult(result);
    }

    /// <summary>
    /// Remove a role from a user
    /// </summary>
    [HttpDelete("{userId:guid}/roles/{roleId:guid}")]
    [HasPermission(Permissions.Roles.Manage)]
    public async Task<IActionResult> RemoveRole(Guid userId, Guid roleId)
    {
        var result = await Mediator.Send(new RemoveUserRoleCommand(userId, roleId));
        return HandleResult(result);
    }

    /// <summary>
    /// Lock or unlock a user account
    /// </summary>
    [HttpPatch("{userId:guid}/lock")]
    [HasPermission(Permissions.Users.Edit)]
    public async Task<IActionResult> LockUser(Guid userId, [FromBody] LockUserRequest request)
    {
        var result = await Mediator.Send(new LockUserCommand(userId, request.Locked, request.Reason));
        return HandleResult(result);
    }
}

public record CreateUserRequest(string Email, string Password, string FirstName, string LastName, string? PhoneNumber, List<Guid>? RoleIds);
public record UpdateUserRequest(string FirstName, string LastName, string? PhoneNumber, bool IsActive, string? AvatarUrl);
public record BulkDeleteUsersRequest(List<Guid> UserIds);
public record AssignRolesRequest(List<Guid> RoleIds);
public record LockUserRequest(bool Locked, string? Reason);
