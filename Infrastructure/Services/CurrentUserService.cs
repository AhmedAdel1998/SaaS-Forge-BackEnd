using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using SaaSForge.Shared.Constants;
using SaaSForge.Shared.Interfaces;

namespace SaaSForge.Infrastructure.Services;

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    public Guid? UserId
    {
        get
        {
            var sub = User?.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User?.FindFirst("sub")?.Value;
            return Guid.TryParse(sub, out var id) ? id : null;
        }
    }

    public string? Email => User?.FindFirst(ClaimTypes.Email)?.Value
        ?? User?.FindFirst("email")?.Value;

    public Guid? TenantId
    {
        get
        {
            var claim = User?.FindFirst(AppConstants.ClaimTypes.TenantId)?.Value;
            return Guid.TryParse(claim, out var id) ? id : null;
        }
    }

    public List<string> Roles => User?.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList() ?? [];

    public List<string> Permissions => User?.FindAll(AppConstants.ClaimTypes.Permissions).Select(c => c.Value).ToList() ?? [];
}
