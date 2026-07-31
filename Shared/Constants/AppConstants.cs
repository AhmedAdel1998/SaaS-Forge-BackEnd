#nullable enable
namespace SaaSForge.Shared.Constants;

public static class AppConstants
{
    public const string MasterDbConnectionName = "MasterDatabase";
    public const string HangfireConnectionName = "HangfireDatabase";

    public static class CacheKeys
    {
        public const string TenantPrefix = "tenant:";
        public const string UserPrefix = "user:";
        public const string PermissionPrefix = "perm:";
        public const string FeatureFlagPrefix = "ff:";
        public const string PlanPrefix = "plan:";
        public const string JwtBlacklistPrefix = "jwt:blacklist:";
        public const string PlanAll = "plan:all";

        public static string TenantConnection(string subdomain) => $"{TenantPrefix}conn:{subdomain}";
        public static string TenantInfo(string subdomain) => $"{TenantPrefix}info:{subdomain}";
        public static string UserPermissions(Guid userId) => $"{PermissionPrefix}{userId}";
        public static string FeatureFlags(Guid tenantId) => $"{FeatureFlagPrefix}{tenantId}";
        public static string JwtBlacklist(string jti) => $"{JwtBlacklistPrefix}{jti}";
    }

    public static class CacheTtl
    {
        public static readonly TimeSpan TenantConnection = TimeSpan.FromMinutes(5);
        public static readonly TimeSpan UserPermissions = TimeSpan.FromMinutes(10);
        public static readonly TimeSpan FeatureFlags = TimeSpan.FromMinutes(15);
        public static readonly TimeSpan Plans = TimeSpan.FromHours(1);
        public static readonly TimeSpan L1PermissionCache = TimeSpan.FromSeconds(30);
    }

    public static class Roles
    {
        public const string SuperAdmin = "SuperAdmin";
        public const string TenantAdmin = "TenantAdmin";
        public const string User = "User";
    }

    public static class Headers
    {
        public const string TenantId = "X-Tenant-Id";
        public const string TenantSubdomain = "X-Tenant-Subdomain";
        public const string CorrelationId = "X-Correlation-Id";
        public const string RequestId = "X-Request-Id";
        public const string Pagination = "X-Pagination";
    }

    public static class ClaimTypes
    {
        public const string TenantId = "tenant_id";
        public const string Subdomain = "subdomain";
        public const string Permissions = "permissions";
        public const string UserId = "sub";
    }

    public static class NotificationTypes
    {
        public const string Info = "info";
        public const string Success = "success";
        public const string Warning = "warning";
        public const string Error = "error";
    }
}
