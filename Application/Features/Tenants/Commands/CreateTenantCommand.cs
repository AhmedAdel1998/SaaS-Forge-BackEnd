using FluentValidation;
using MediatR;
using Microsoft.Extensions.Options;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Auth.DTOs;
using SaaSForge.Application.Features.Tenants.DTOs;
using SaaSForge.Domain.Entities.Master;
using SaaSForge.Shared.Configuration;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Tenants.Commands;

public record CreateTenantCommand(
    string Name,
    string Subdomain,
    string AdminEmail,
    string AdminPassword,
    string AdminFirstName,
    string AdminLastName,
    Guid PlanId,
    string IpAddress = "unknown") : IRequest<Result<TenantRegistrationDto>>;

public class CreateTenantCommandValidator : AbstractValidator<CreateTenantCommand>
{
    public CreateTenantCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Subdomain).NotEmpty().MaximumLength(63)
            .Matches("^[a-z0-9]([a-z0-9-]*[a-z0-9])?$")
            .WithMessage("Subdomain must be lowercase alphanumeric with optional hyphens.");
        RuleFor(x => x.AdminEmail).NotEmpty().EmailAddress();
        RuleFor(x => x.AdminPassword).NotEmpty().MinimumLength(8)
            .Matches("[A-Z]").WithMessage("Password must contain at least one uppercase letter.")
            .Matches("[a-z]").WithMessage("Password must contain at least one lowercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain at least one digit.")
            .Matches("[^a-zA-Z0-9]").WithMessage("Password must contain at least one special character.");
        RuleFor(x => x.AdminFirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.AdminLastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PlanId).NotEmpty();
    }
}

public class CreateTenantCommandHandler(
    IMasterUnitOfWork masterUow,
    ITenantDatabaseManager tenantDbManager,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    IOptions<TenantDatabaseSettings> tenantDatabaseSettings)
    : IRequestHandler<CreateTenantCommand, Result<TenantRegistrationDto>>
{
    public async Task<Result<TenantRegistrationDto>> Handle(CreateTenantCommand request, CancellationToken cancellationToken)
    {
        if (await masterUow.Tenants.SubdomainExistsAsync(request.Subdomain, cancellationToken))
            return Result<TenantRegistrationDto>.Failure("Subdomain is already taken.", 409);

        var plan = await masterUow.Plans.GetByIdAsync(request.PlanId, cancellationToken);
        if (plan is null)
            return Result<TenantRegistrationDto>.Failure("Invalid plan.", 400);

        var databaseName = $"{tenantDatabaseSettings.Value.DatabaseNamePrefix}{request.Subdomain}";
        var connectionString = tenantDatabaseSettings.Value.ConnectionStringTemplate
            .Replace("{DatabaseName}", databaseName, StringComparison.OrdinalIgnoreCase)
            .Replace("{Subdomain}", request.Subdomain, StringComparison.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(connectionString) || connectionString.Contains('{'))
            return Result<TenantRegistrationDto>.Failure("Tenant database connection template is not configured correctly.", 500);

        // Provision the tenant database and run migrations
        await tenantDbManager.ProvisionTenantDatabaseAsync(connectionString, cancellationToken);

        var tenant = Tenant.Create(request.Name, request.Subdomain, request.AdminEmail, connectionString);

        // Save tenant first to avoid circular FK dependency (Tenant <-> Subscription)
        await masterUow.Tenants.AddAsync(tenant, cancellationToken);
        await masterUow.SaveChangesAsync(cancellationToken);

        // Now create the trial subscription and link it back to the tenant
        var subscription = Subscription.CreateTrial(tenant.Id, plan.Id, plan.TrialDays);
        await masterUow.Subscriptions.AddAsync(subscription, cancellationToken);
        tenant.CurrentSubscriptionId = subscription.Id;
        await masterUow.SaveChangesAsync(cancellationToken);

        tenant.Activate();
        await masterUow.SaveChangesAsync(cancellationToken);

        // Generate tokens so the user is logged in immediately. The refresh token is created
        // before seeding so it can be written into the tenant database in the same insert.
        var refreshTokenValue = tokenService.GenerateRefreshToken();

        // Create the admin user in the tenant database
        var hashedPassword = passwordHasher.Hash(request.AdminPassword);
        var adminResult = await tenantDbManager.SeedAdminUserAsync(
            connectionString, request.AdminEmail, hashedPassword,
            request.AdminFirstName, request.AdminLastName, tenant.Id,
            refreshTokenValue, DateTime.UtcNow.Add(tokenService.RefreshTokenLifetime),
            request.IpAddress, cancellationToken);

        var accessToken = tokenService.GenerateAccessToken(
            adminResult.UserId, request.AdminEmail, tenant.Id, tenant.Subdomain,
            adminResult.Roles, adminResult.Permissions);

        return Result<TenantRegistrationDto>.Success(new TenantRegistrationDto
        {
            Tenant = new TenantDto
            {
                Id = tenant.Id,
                Name = tenant.Name,
                Subdomain = tenant.Subdomain,
                AdminEmail = tenant.AdminEmail,
                Status = tenant.Status.ToString(),
                CreatedAt = tenant.CreatedAt
            },
            Auth = new AuthTokensDto
            {
                AccessToken = accessToken,
                RefreshToken = refreshTokenValue,
                AccessTokenExpires = DateTime.UtcNow.Add(tokenService.AccessTokenLifetime),
                User = new UserInfoDto
                {
                    Id = adminResult.UserId,
                    Email = request.AdminEmail,
                    FirstName = request.AdminFirstName,
                    LastName = request.AdminLastName,
                    Roles = adminResult.Roles,
                    Permissions = adminResult.Permissions
                }
            }
        }, 201);
    }
}
