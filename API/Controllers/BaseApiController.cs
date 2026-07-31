using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using SaaSForge.Shared.Models;

namespace SaaSForge.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Produces("application/json")]
public abstract class BaseApiController : ControllerBase
{
    private ISender? _mediator;
    protected ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    protected string IpAddress => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    protected IActionResult HandleResult<T>(Result<T> result)
    {
        if (result.IsSuccess)
        {
            return result.StatusCode == 201
                ? StatusCode(201, ApiResponse<T>.Ok(result.Data!))
                : Ok(ApiResponse<T>.Ok(result.Data!));
        }

        return StatusCode(result.StatusCode, ApiResponse<T>.Fail(result.Error!, result.Errors));
    }

    protected IActionResult HandleResult(Result result)
    {
        if (result.IsSuccess)
            return Ok(new { success = true });

        return StatusCode(result.StatusCode, ApiResponse<object>.Fail(result.Error!, result.Errors));
    }
}
