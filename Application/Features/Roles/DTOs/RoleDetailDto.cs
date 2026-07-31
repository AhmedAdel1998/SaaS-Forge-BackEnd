#nullable enable
using SaaSForge.Application.Features.Permissions.DTOs;

namespace SaaSForge.Application.Features.Roles.DTOs;

public class RoleDetailDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsSystemRole { get; set; }
    public List<PermissionDto> Permissions { get; set; } = [];
}
