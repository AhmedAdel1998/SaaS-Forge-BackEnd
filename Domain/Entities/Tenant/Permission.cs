using SaaSForge.Domain.Common;
using SaaSForge.Domain.Enums;

namespace SaaSForge.Domain.Entities.Tenant;

public class Permission : BaseEntity
{
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public PermissionLevel Level { get; set; }
    public string? Group { get; set; }
    public bool IsSystemPermission { get; set; }

    public ICollection<RolePermission> RolePermissions { get; set; } = [];
}
