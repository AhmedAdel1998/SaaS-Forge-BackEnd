using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Persistence.Contexts;
using SaaSForge.Persistence.Interceptors;
using SaaSForge.Persistence.Tenancy;
using SaaSForge.Persistence.UnitOfWork;
using SaaSForge.Shared.Constants;
using SaaSForge.Shared.Interfaces;

namespace SaaSForge.Persistence;

public static class DependencyInjection
{
    public static IServiceCollection AddPersistenceServices(this IServiceCollection services, IConfiguration configuration)
    {
        // Master DbContext - singleton connection string.
        // Interceptors are attached here too; without them domain events raised by master
        // aggregates (Tenant, Subscription) are collected but never dispatched.
        services.AddDbContext<MasterDbContext>((sp, options) =>
        {
            options.UseSqlServer(
                configuration.GetConnectionString(AppConstants.MasterDbConnectionName),
                b => b.MigrationsAssembly(typeof(MasterDbContext).Assembly.FullName));

            options.AddInterceptors(
                sp.GetRequiredService<AuditableEntityInterceptor>(),
                sp.GetRequiredService<DomainEventDispatcherInterceptor>());
        });

        // Tenant DbContext - dynamic connection per request
        services.AddDbContext<TenantDbContext>((sp, options) =>
        {
            var tenantService = sp.GetRequiredService<ICurrentTenantService>();
            if (!string.IsNullOrEmpty(tenantService.ConnectionString))
            {
                options.UseSqlServer(tenantService.ConnectionString);
            }

            var auditInterceptor = sp.GetRequiredService<AuditableEntityInterceptor>();
            var domainEventInterceptor = sp.GetRequiredService<DomainEventDispatcherInterceptor>();
            options.AddInterceptors(auditInterceptor, domainEventInterceptor);
        });

        services.AddScoped<AuditableEntityInterceptor>();
        services.AddScoped<DomainEventDispatcherInterceptor>();

        // Unit of Work registrations
        services.AddScoped<IMasterUnitOfWork, MasterUnitOfWork>();
        services.AddScoped<ITenantUnitOfWork, TenantUnitOfWork>();

        // Tenant connection resolver
        services.AddScoped<ITenantConnectionResolver, TenantConnectionResolver>();

        // Tenant database provisioning
        services.AddTransient<ITenantDatabaseManager, TenantDatabaseManager>();

        return services;
    }
}
