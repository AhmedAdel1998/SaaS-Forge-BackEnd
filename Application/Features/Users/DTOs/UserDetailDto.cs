#nullable enable
namespace SaaSForge.Application.Features.Users.DTOs;

public class UserDetailDto
{
    public Guid Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? AvatarUrl { get; set; }
    public bool IsActive { get; set; }
    public bool EmailConfirmed { get; set; }
    public int FailedLoginAttempts { get; set; }
    public DateTime? LockoutEnd { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<string> Roles { get; set; } = [];
}

public class BulkDeleteResultDto
{
    public int DeletedCount { get; set; }
    public List<Guid> SkippedIds { get; set; } = [];
}

public class AvatarUploadResultDto
{
    public string AvatarUrl { get; set; } = string.Empty;
}

public class MarkNotificationsResultDto
{
    public int MarkedCount { get; set; }
}

public class DeleteNotificationsResultDto
{
    public int DeletedCount { get; set; }
}
