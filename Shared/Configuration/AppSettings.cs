#nullable enable
using System.ComponentModel.DataAnnotations;

namespace SaaSForge.Shared.Configuration;

public class JwtSettings
{
    [Required]
    [MinLength(64, ErrorMessage = "JWT Secret must be at least 64 characters long.")]
    public string Secret { get; set; } = string.Empty;

    [Required]
    public string Issuer { get; set; } = string.Empty;

    [Required]
    public string Audience { get; set; } = string.Empty;

    [Range(1, 60)]
    public int AccessTokenExpirationMinutes { get; set; } = 15;

    [Range(1, 90)]
    public int RefreshTokenExpirationDays { get; set; } = 7;

    public bool UseRsaSigningInProduction { get; set; }
    public string? RsaPrivateKeyPath { get; set; }
}

public class RedisSettings
{
    public string ConnectionString { get; set; } = "localhost:6379";
    public string InstanceName { get; set; } = "SaaSForge:";
    public bool EnableSignalRBackplane { get; set; }
}

public class EmailSettings
{
    public string SmtpHost { get; set; } = string.Empty;
    public int SmtpPort { get; set; } = 587;
    public string SmtpUsername { get; set; } = string.Empty;
    public string SmtpPassword { get; set; } = string.Empty;
    public bool UseSsl { get; set; } = true;
    public string FromEmail { get; set; } = string.Empty;
    public string FromName { get; set; } = "SaaS Forge";
}

public class TenantDatabaseSettings
{
    public string ConnectionStringTemplate { get; set; } =
        "Server=.;Database={DatabaseName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";
    public string DatabaseNamePrefix { get; set; } = "SaaSForge_Tenant_";
}

public class PaymentSettings
{
    public string Provider { get; set; } = "NoOp";
}

public class HangfireSettings
{
    public string ConnectionString { get; set; } = string.Empty;
    public string DashboardPath { get; set; } = "/hangfire";
    public string Username { get; set; } = "admin";
    public string Password { get; set; } = string.Empty;
}

public class CorsSettings
{
    public string[] AllowedOrigins { get; set; } = [];
}

public class AppSettingsConfig
{
    public string FrontendUrl { get; set; } = "https://localhost:3000";
}

public class PerformanceSettings
{
    public int SlowQueryThresholdMs { get; set; } = 500;
    public int CriticalQueryThresholdMs { get; set; } = 2000;
}
