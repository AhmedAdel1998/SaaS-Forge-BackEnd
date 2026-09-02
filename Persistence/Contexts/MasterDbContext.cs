using Microsoft.EntityFrameworkCore;
using SaaSForge.Domain.Entities.Master;

namespace SaaSForge.Persistence.Contexts;

public class MasterDbContext : DbContext
{
    public MasterDbContext(DbContextOptions<MasterDbContext> options) : base(options) { }

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Plan> Plans => Set<Plan>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        ModelConventions.UseApplicationGeneratedKeys(modelBuilder);

        modelBuilder.Entity<Tenant>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Subdomain).IsUnique();
            entity.Property(e => e.Name).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Subdomain).HasMaxLength(63).IsRequired();
            entity.Property(e => e.ConnectionString).HasMaxLength(500).IsRequired();
            entity.Property(e => e.AdminEmail).HasMaxLength(256).IsRequired();
            entity.Property(e => e.LogoUrl).HasMaxLength(500);
            entity.Property(e => e.CustomDomain).HasMaxLength(200);
            entity.Property(e => e.Timezone).HasMaxLength(50).HasDefaultValue("UTC");
            entity.Property(e => e.Locale).HasMaxLength(10).HasDefaultValue("en-US");
            entity.Ignore(e => e.DomainEvents);
            entity.HasQueryFilter(e => !e.IsDeleted);

            entity.HasOne(e => e.CurrentSubscription)
                .WithMany()
                .HasForeignKey(e => e.CurrentSubscriptionId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Plan>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).HasMaxLength(100).IsRequired();
            entity.Property(e => e.Description).HasMaxLength(500);
            entity.Property(e => e.MonthlyPrice).HasPrecision(18, 2);
            entity.Property(e => e.YearlyPrice).HasPrecision(18, 2);
            entity.Property(e => e.FeatureFlagsJson).HasMaxLength(4000).HasDefaultValue("{}");
            entity.Ignore(e => e.DomainEvents);
            entity.HasQueryFilter(e => !e.IsDeleted);
        });

        modelBuilder.Entity<Subscription>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.CurrentPrice).HasPrecision(18, 2);
            entity.Property(e => e.Currency).HasMaxLength(10).HasDefaultValue("USD");
            entity.Property(e => e.ExternalSubscriptionId).HasMaxLength(200);
            entity.Property(e => e.ExternalCustomerId).HasMaxLength(200);
            entity.Ignore(e => e.DomainEvents);
            entity.HasQueryFilter(e => !e.IsDeleted);

            entity.HasOne(e => e.Tenant)
                .WithMany(t => t.Subscriptions)
                .HasForeignKey(e => e.TenantId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Plan)
                .WithMany(p => p.Subscriptions)
                .HasForeignKey(e => e.PlanId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        SeedData(modelBuilder);
    }

    private static void SeedData(ModelBuilder modelBuilder)
    {
        var freePlanId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var starterPlanId = Guid.Parse("00000000-0000-0000-0000-000000000002");
        var proPlanId = Guid.Parse("00000000-0000-0000-0000-000000000003");
        var enterprisePlanId = Guid.Parse("00000000-0000-0000-0000-000000000004");

        modelBuilder.Entity<Plan>().HasData(
            new Plan
            {
                Id = freePlanId,
                Name = "Free",
                Description = "Get started with basic features",
                Tier = Domain.Enums.PlanTier.Free,
                MonthlyPrice = 0,
                YearlyPrice = 0,
                MaxUsers = 5,
                MaxStorageBytes = 1_073_741_824, // 1 GB
                MaxApiCallsPerMonth = 1000,
                RateLimitPerMinute = 30,
                TrialDays = 0,
                SortOrder = 1,
                FeatureFlagsJson = """{"analytics":false,"export":false,"sso":false,"api_access":true,"custom_branding":false}""",
                CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            },
            new Plan
            {
                Id = starterPlanId,
                Name = "Starter",
                Description = "Perfect for small teams",
                Tier = Domain.Enums.PlanTier.Starter,
                MonthlyPrice = 29,
                YearlyPrice = 290,
                MaxUsers = 25,
                MaxStorageBytes = 10_737_418_240, // 10 GB
                MaxApiCallsPerMonth = 10_000,
                RateLimitPerMinute = 60,
                TrialDays = 14,
                SortOrder = 2,
                FeatureFlagsJson = """{"analytics":true,"export":true,"sso":false,"api_access":true,"custom_branding":false}""",
                CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            },
            new Plan
            {
                Id = proPlanId,
                Name = "Professional",
                Description = "For growing businesses",
                Tier = Domain.Enums.PlanTier.Professional,
                MonthlyPrice = 79,
                YearlyPrice = 790,
                MaxUsers = 100,
                MaxStorageBytes = 107_374_182_400, // 100 GB
                MaxApiCallsPerMonth = 100_000,
                RateLimitPerMinute = 120,
                TrialDays = 14,
                SortOrder = 3,
                FeatureFlagsJson = """{"analytics":true,"export":true,"sso":true,"api_access":true,"custom_branding":true}""",
                CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            },
            new Plan
            {
                Id = enterprisePlanId,
                Name = "Enterprise",
                Description = "Unlimited power for large organizations",
                Tier = Domain.Enums.PlanTier.Enterprise,
                MonthlyPrice = 249,
                YearlyPrice = 2490,
                MaxUsers = int.MaxValue,
                MaxStorageBytes = 1_099_511_627_776, // 1 TB
                MaxApiCallsPerMonth = int.MaxValue,
                RateLimitPerMinute = 600,
                TrialDays = 30,
                SortOrder = 4,
                FeatureFlagsJson = """{"analytics":true,"export":true,"sso":true,"api_access":true,"custom_branding":true,"priority_support":true,"dedicated_infrastructure":true}""",
                CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            }
        );
    }
}
