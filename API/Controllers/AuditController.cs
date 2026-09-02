using Microsoft.AspNetCore.Authorization;
using SaaSForge.Infrastructure.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaaSForge.Application.Features.Audit.Queries;
using SaaSForge.Domain.Enums;

namespace SaaSForge.Api.Controllers;

[Authorize]
public class AuditController : BaseApiController
{
    /// <summary>
    /// Get paginated audit logs
    /// </summary>
    [HttpGet]
    [HasPermission(Permissions.Audit.View)]
    public async Task<IActionResult> GetAuditLogs(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] Guid? userId = null,
        [FromQuery] string? entityType = null,
        [FromQuery] AuditAction? action = null,
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null)
    {
        var result = await Mediator.Send(new GetAuditLogsQuery(pageNumber, pageSize, userId, entityType, action, from, to));
        return HandleResult(result);
    }
}
