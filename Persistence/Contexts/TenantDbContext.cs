using Microsoft.EntityFrameworkCore;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Domain.Enums;
using SaaSForge.Shared.Interfaces;

namespace SaaSForge.Persistence.Contexts;

public class TenantDbContext : DbContext
{
    private readonly ICurrentTenantService _tenantService;

    public TenantDbContext(DbContextOptions<TenantDbContext> options, ICurrentTenantService tenantService)
        : base(options)
    {
        _tenantService = tenantService;
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AppNotification> Notifications => Set<AppNotification>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<EmailVerificationToken> EmailVerificationTokens => Set<EmailVerificationToken>();
    public DbSet<UsageReport> UsageReports => Set<UsageReport>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!string.IsNullOrEmpty(_tenantService.ConnectionString))
        {
            optionsBuilder.UseSqlServer(_tenantService.ConnectionString);
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        ModelConventions.UseApplicationGeneratedKeys(modelBuilder);

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Email).IsUnique();
            entity.Property(e => e.Email).HasMaxLength(256).IsRequired();
            entity.Property(e => e.PasswordHash).HasMaxLength(500).IsRequired();
            entity.Property(e => e.FirstName).HasMaxLength(100).IsRequired();
            entity.Property(e => e.LastName).HasMaxLength(100).IsRequired();
            entity.Property(e => e.PhoneNumber).HasMaxLength(20);
            entity.Property(e => e.AvatarUrl).HasMaxLength(500);
            entity.Ignore(e => e.FullName);
            entity.Ignore(e => e.IsLockedOut);
            entity.Ignore(e => e.DomainEvents);
            entity.HasQueryFilter(e => !e.IsDeleted);
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Name).IsUnique();
            entity.Property(e => e.Name).HasMaxLength(100).IsRequired();
            entity.Ignore(e => e.DomainEvents);
            entity.Property(e => e.Description).HasMaxLength(500);
            entity.HasQueryFilter(e => !e.IsDeleted);
        });

        modelBuilder.Entity<Permission>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Key).IsUnique();
            entity.Property(e => e.Key).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Name).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Description).HasMaxLength(500);
            entity.Property(e => e.Group).HasMaxLength(100);
            entity.Ignore(e => e.DomainEvents);
            entity.HasQueryFilter(e => !e.IsDeleted);
        });

        modelBuilder.Entity<UserRole>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.UserId, e.RoleId }).IsUnique();
            entity.Ignore(e => e.DomainEvents);
            entity.HasOne(e => e.User).WithMany(u => u.UserRoles).HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Role).WithMany(r => r.UserRoles).HasForeignKey(e => e.RoleId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RolePermission>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.RoleId, e.PermissionId }).IsUnique();
            entity.Ignore(e => e.DomainEvents);
            entity.HasOne(e => e.Role).WithMany(r => r.RolePermissions).HasForeignKey(e => e.RoleId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Permission).WithMany(p => p.RolePermissions).HasForeignKey(e => e.PermissionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Token).IsUnique();
            entity.HasIndex(e => e.FamilyId);
            entity.HasIndex(e => new { e.UserId, e.IsActive }).HasFilter(null);
            entity.Property(e => e.Token).HasMaxLength(500).IsRequired();
            entity.Property(e => e.ReplacedByToken).HasMaxLength(500);
            entity.Property(e => e.RevokedReason).HasMaxLength(500);
            entity.Property(e => e.CreatedByIp).HasMaxLength(50);
            entity.Property(e => e.RevokedByIp).HasMaxLength(50);
            entity.Property(e => e.DeviceFingerprint).HasMaxLength(500);
            entity.Ignore(e => e.IsExpired);
            entity.Ignore(e => e.IsRevoked);
            entity.Ignore(e => e.IsActive);
            entity.Ignore(e => e.DomainEvents);
            entity.HasOne(e => e.User).WithMany(u => u.RefreshTokens).HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.EntityType).HasMaxLength(200).IsRequired();
            entity.Property(e => e.EntityId).HasMaxLength(100);
            entity.Property(e => e.UserEmail).HasMaxLength(256);
            entity.Property(e => e.IpAddress).HasMaxLength(50);
            entity.Property(e => e.UserAgent).HasMaxLength(500);
            entity.Ignore(e => e.DomainEvents);
            entity.HasIndex(e => new { e.EntityType, e.EntityId });
            entity.HasIndex(e => e.CreatedAt);
        });

        modelBuilder.Entity<AppNotification>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.UserId, e.IsRead, e.CreatedAt });
            entity.HasIndex(e => new { e.UserId, e.CreatedAt });
            entity.Property(e => e.Title).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Message).HasMaxLength(1000).IsRequired();
            entity.Property(e => e.Type).HasMaxLength(20).IsRequired();
            entity.Property(e => e.ActionUrl).HasMaxLength(500);
            entity.Ignore(e => e.DomainEvents);
        });

        modelBuilder.Entity<PasswordResetToken>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.TokenHash).IsUnique();
            entity.HasIndex(e => new { e.UserId, e.IsUsed });
            entity.Property(e => e.TokenHash).HasMaxLength(128).IsRequired();
            entity.Ignore(e => e.IsExpired);
            entity.Ignore(e => e.IsValid);
            entity.Ignore(e => e.DomainEvents);
        });

        modelBuilder.Entity<EmailVerificationToken>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.TokenHash).IsUnique();
            entity.HasIndex(e => new { e.UserId, e.IsUsed });
            entity.Property(e => e.TokenHash).HasMaxLength(128).IsRequired();
            entity.Ignore(e => e.IsExpired);
            entity.Ignore(e => e.IsValid);
            entity.Ignore(e => e.DomainEvents);
        });

        modelBuilder.Entity<UsageReport>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.TenantId, e.Year, e.Month }).IsUnique();
            entity.Ignore(e => e.DomainEvents);
        });

        SeedDefaultRolesAndPermissions(modelBuilder);
    }

    private static void SeedDefaultRolesAndPermissions(ModelBuilder modelBuilder)
    {
        var adminRoleId = Guid.Parse("10000000-0000-0000-0000-000000000001");
        var userRoleId = Guid.Parse("10000000-0000-0000-0000-000000000002");

        modelBuilder.Entity<Role>().HasData(
            new Role { Id = adminRoleId, Name = "TenantAdmin", Description = "Full tenant administrator", IsSystemRole = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
            new Role { Id = userRoleId, Name = "User", Description = "Standard user", IsSystemRole = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) }
        );

        var permissions = new[]
        {
            new Permission { Id = Guid.Parse("20000000-0000-0000-0000-000000000001"), Key = "users.view", Name = "View Users", Level = PermissionLevel.Page, Group = "Users", IsSystemPermission = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
            new Permission { Id = Guid.Parse("20000000-0000-0000-0000-000000000002"), Key = "users.create", Name = "Create Users", Level = PermissionLevel.Action, Group = "Users", IsSystemPermission = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
            new Permission { Id = Guid.Parse("20000000-0000-0000-0000-000000000003"), Key = "users.edit", Name = "Edit Users", Level = PermissionLevel.Action, Group = "Users", IsSystemPermission = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
            new Permission { Id = Guid.Parse("20000000-0000-0000-0000-000000000004"), Key = "users.delete", Name = "Delete Users", Level = PermissionLevel.Action, Group = "Users", IsSystemPermission = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
            new Permission { Id = Guid.Parse("20000000-0000-0000-0000-000000000005"), Key = "roles.view", Name = "View Roles", Level = PermissionLevel.Page, Group = "Roles", IsSystemPermission = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
            new Permission { Id = Guid.Parse("20000000-0000-0000-0000-000000000006"), Key = "roles.manage", Name = "Manage Roles", Level = PermissionLevel.Action, Group = "Roles", IsSystemPermission = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
            new Permission { Id = Guid.Parse("20000000-0000-0000-0000-000000000007"), Key = "settings.view", Name = "View Settings", Level = PermissionLevel.Page, Group = "Settings", IsSystemPermission = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
            new Permission { Id = Guid.Parse("20000000-0000-0000-0000-000000000008"), Key = "settings.manage", Name = "Manage Settings", Level = PermissionLevel.Action, Group = "Settings", IsSystemPermission = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
            new Permission { Id = Guid.Parse("20000000-0000-0000-0000-000000000009"), Key = "audit.view", Name = "View Audit Logs", Level = PermissionLevel.Page, Group = "Audit", IsSystemPermission = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
            new Permission { Id = Guid.Parse("20000000-0000-0000-0000-00000000000A"), Key = "subscription.view", Name = "View Subscription", Level = PermissionLevel.Page, Group = "Billing", IsSystemPermission = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
            new Permission { Id = Guid.Parse("20000000-0000-0000-0000-00000000000B"), Key = "subscription.manage", Name = "Manage Subscription", Level = PermissionLevel.Action, Group = "Billing", IsSystemPermission = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
            new Permission { Id = Guid.Parse("20000000-0000-0000-0000-00000000000C"), Key = "dashboard.view", Name = "View Dashboard", Level = PermissionLevel.App, Group = "Dashboard", IsSystemPermission = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) }
        };

        modelBuilder.Entity<Permission>().HasData(permissions);

        // Admin gets all permissions
        var adminRolePermissions = permissions.Select((p, i) => new RolePermission
        {
            Id = Guid.Parse($"30000000-0000-0000-0000-{(i + 1):D12}"),
            RoleId = adminRoleId,
            PermissionId = p.Id,
            CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        }).ToArray();

        // User gets view permissions only
        var viewPermissionIds = permissions.Where(p => p.Key.EndsWith(".view")).Select(p => p.Id).ToList();
        var userRolePermissions = viewPermissionIds.Select((pid, i) => new RolePermission
        {
            Id = Guid.Parse($"30000000-0000-0000-0001-{(i + 1):D12}"),
            RoleId = userRoleId,
            PermissionId = pid,
            CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        }).ToArray();

        modelBuilder.Entity<RolePermission>().HasData(adminRolePermissions.Concat(userRolePermissions));
    }
}
