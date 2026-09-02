namespace SaaSForge.Infrastructure.Authorization;

/// <summary>
/// Permission keys seeded into every tenant database (see TenantDbContext seeding).
/// Kept as constants so endpoint guards cannot drift from the seeded rows.
/// </summary>
public static class Permissions
{
    public static class Users
    {
        public const string View = "users.view";
        public const string Create = "users.create";
        public const string Edit = "users.edit";
        public const string Delete = "users.delete";
    }

    public static class Roles
    {
        public const string View = "roles.view";
        public const string Manage = "roles.manage";
    }

    public static class Settings
    {
        public const string View = "settings.view";
        public const string Manage = "settings.manage";
    }

    public static class Audit
    {
        public const string View = "audit.view";
    }

    public static class Subscription
    {
        public const string View = "subscription.view";
        public const string Manage = "subscription.manage";
    }

    public static class Dashboard
    {
        public const string View = "dashboard.view";
    }

    /// <summary>Every seeded key, used by tests to keep this list and the seed data in sync.</summary>
    public static readonly IReadOnlyList<string> All =
    [
        Users.View, Users.Create, Users.Edit, Users.Delete,
        Roles.View, Roles.Manage,
        Settings.View, Settings.Manage,
        Audit.View,
        Subscription.View, Subscription.Manage,
        Dashboard.View
    ];
}
