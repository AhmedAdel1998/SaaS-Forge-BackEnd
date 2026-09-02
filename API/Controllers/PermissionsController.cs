using Microsoft.AspNetCore.Authorization;
using SaaSForge.Infrastructure.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaaSForge.Application.Features.Permissions.Queries;

namespace SaaSForge.Api.Controllers;

[Authorize]
public class PermissionsController : BaseApiController
{
    /// <summary>
    /// Get all available permissions
    /// </summary>
    [HttpGet]
    [HasPermission(Permissions.Roles.View)]
    public async Task<IActionResult> GetPermissions()
    {
        var result = await Mediator.Send(new GetPermissionsQuery());
        return HandleResult(result);
    }
}
