# SaaS Forge — Full Technical Documentation

> **Version:** 2.0  
> **Last Updated:** April 13, 2026  
> **Architecture:** Clean Architecture + CQRS (MediatR)  
> **Runtime:** .NET 9

---

## Table of Contents

1. [Project Overview](#1-project-overview)
2. [Architecture](#2-architecture)
3. [Domain Layer](#3-domain-layer)
4. [Application Layer](#4-application-layer)
5. [Infrastructure Layer](#5-infrastructure-layer)
6. [Persistence Layer](#6-persistence-layer)
7. [Shared Layer](#7-shared-layer)
8. [API Layer](#8-api-layer)
9. [Multi-Tenancy](#9-multi-tenancy)
10. [Authentication & Authorization](#10-authentication--authorization)
11. [API Endpoints Reference](#11-api-endpoints-reference)
12. [SignalR Real-Time Notifications](#12-signalr-real-time-notifications)
13. [Background Jobs](#13-background-jobs)
14. [Caching Strategy](#14-caching-strategy)
15. [Feature Flags](#15-feature-flags)
16. [Email Service](#16-email-service)
17. [Payment Integration](#17-payment-integration)
18. [Error Handling](#18-error-handling)
19. [Configuration Reference](#19-configuration-reference)
20. [Deployment](#20-deployment)

---

## 1. Project Overview

SaaS Forge is a production-ready, multi-tenant SaaS backend featuring:

- Full tenant isolation via database-per-tenant strategy
- JWT authentication with refresh token rotation and access token blacklisting
- RBAC (Role-Based Access Control) with granular permissions
- Real-time notifications via SignalR (with optional Redis backplane)
- Background job processing via Hangfire
- Distributed caching via Redis
- Domain event dispatching with automated event handlers
- Email templating system with 9 pre-built templates
- Comprehensive audit logging with JSON diffs
- Native .NET rate limiting and response compression

### Key Technologies

| Technology | Version | Purpose |
|---|---|---|
| .NET | 9.0 | Runtime |
| ASP.NET Core | 9.0 | Web framework |
| Entity Framework Core | 9.0 | ORM |
| MediatR | 12.4.1 | CQRS + Domain events |
| FluentValidation | 11.11.0 | Input validation |
| Serilog | 4.2.0 | Structured logging |
| StackExchange.Redis | 2.8.24 | Distributed cache |
| Hangfire | 1.8.17 | Background jobs |
| SignalR | 9.0 | Real-time (with Redis backplane option) |
| Swagger / Swashbuckle | 7.2.0 | API documentation |
| System.Threading.RateLimiting | 9.0 | Native rate limiting |
| Response Compression | 9.0 | Brotli + Gzip |
| System.IdentityModel.Tokens.Jwt | 8.3.1 | JWT parsing for blacklist |

---

## 2. Architecture

### Clean Architecture Layers

```
┌─────────────────────────────────────────────────────────────┐
│  API (Presentation)                                         │
│  Controllers, Middleware, Hubs, Services, Email Templates    │
├─────────────────────────────────────────────────────────────┤
│  Application                                                │
│  CQRS Features, Behaviors, DTOs, Interfaces, Event Handlers │
├─────────────────────────────────────────────────────────────┤
│  Infrastructure                                             │
│  Auth, Cache, Email, Payment, Hangfire, Services             │
├─────────────────────────────────────────────────────────────┤
│  Persistence                                                │
│  DbContexts, Repositories, Migrations, Interceptors, UoW    │
├─────────────────────────────────────────────────────────────┤
│  Domain                                                     │
│  Entities, Enums, Events, Value Objects                      │
├─────────────────────────────────────────────────────────────┤
│  Shared                                                     │
│  Configuration, Constants, Exceptions, Models, Interfaces    │
└─────────────────────────────────────────────────────────────┘
```

### Folder Structure

```
SaaSForge/
├── API/
│   ├── Controllers/
│   │   ├── AuthController.cs
│   │   ├── BaseApiController.cs
│   │   ├── NotificationsController.cs
│   │   ├── PermissionsController.cs
│   │   ├── RolesController.cs
│   │   ├── SubscriptionsController.cs
│   │   ├── TenantsController.cs
│   │   └── UsersController.cs
│   ├── Hubs/
│   │   └── NotificationHub.cs
│   ├── Middleware/
│   │   ├── CorrelationIdMiddleware.cs
│   │   ├── GlobalExceptionMiddleware.cs
│   │   ├── JwtBlacklistMiddleware.cs
│   │   ├── SecurityHeadersMiddleware.cs
│   │   └── TenantResolutionMiddleware.cs
│   ├── Services/
│   │   └── SignalRRealtimeSender.cs
│   ├── EmailTemplates/
│   │   ├── AccountLocked.html
│   │   ├── EmailVerification.html
│   │   ├── PasswordChanged.html
│   │   ├── PasswordReset.html
│   │   ├── SubscriptionExpiring.html
│   │   ├── SubscriptionUpdated.html
│   │   ├── TenantCreated.html
│   │   ├── UserInvitation.html
│   │   └── Welcome.html
│   ├── Program.cs
│   └── appsettings.json
├── Application/
│   ├── Common/
│   │   ├── Behaviors/
│   │   │   ├── CachingBehavior.cs
│   │   │   ├── LoggingBehavior.cs
│   │   │   ├── PerformanceBehavior.cs
│   │   │   ├── TenantIsolationBehavior.cs
│   │   │   └── ValidationBehavior.cs
│   │   └── Interfaces/
│   │       ├── IAuditLogService.cs
│   │       ├── ICacheableQuery.cs
│   │       ├── ICacheInvalidationService.cs
│   │       ├── IEmailTemplateService.cs
│   │       ├── IFileStorageService.cs
│   │       ├── INotificationService.cs
│   │       ├── IRealtimeSender.cs
│   │       └── ITransactionalCommand.cs
│   ├── DomainEventNotification.cs
│   ├── Features/
│   │   ├── Auth/
│   │   │   ├── Commands/ (Login, Register, RefreshToken, RevokeToken,
│   │   │   │              RevokeAccessToken, ForgotPassword,
│   │   │   │              ResetPassword, ChangePassword,
│   │   │   │              SendVerificationEmail, VerifyEmail)
│   │   │   └── EventHandlers/
│   │   │       └── UserLoggedInEventHandler.cs
│   │   ├── Notifications/
│   │   │   ├── Commands/ (MarkRead, MarkAllRead, Delete, DeleteAllRead)
│   │   │   └── Queries/ (GetNotifications)
│   │   ├── Permissions/
│   │   │   └── Queries/ (GetPermissions)
│   │   ├── Roles/
│   │   │   ├── Commands/ (CreateRole, UpdateRole, DeleteRole)
│   │   │   └── Queries/ (GetRoles, GetRoleById)
│   │   ├── Subscriptions/
│   │   │   ├── EventHandlers/
│   │   │   │   └── SubscriptionChangedEventHandler.cs
│   │   │   └── Queries/ (GetPlans, GetTenantSubscriptions)
│   │   ├── Tenants/
│   │   │   ├── Commands/ (CreateTenant)
│   │   │   ├── EventHandlers/
│   │   │   │   └── UserCreatedEventHandler.cs
│   │   │   └── Queries/ (GetTenantById, ResolveTenant)
│   │   └── Users/
│   │       ├── Commands/ (CreateUser, UpdateUser, DeleteUser,
│   │       │              BulkDeleteUsers, AssignUserRoles,
│   │       │              RemoveUserRole, LockUser)
│   │       └── Queries/ (GetUsers, GetUserById)
│   └── DependencyInjection.cs
├── Domain/
│   ├── Common/
│   │   ├── BaseEntity.cs
│   │   └── DomainEvent.cs
│   ├── Entities/
│   │   ├── Master/
│   │   │   ├── Plan.cs
│   │   │   ├── Subscription.cs
│   │   │   └── Tenant.cs
│   │   └── Tenant/
│   │       ├── AppNotification.cs
│   │       ├── AuditLog.cs
│   │       ├── EmailVerificationToken.cs
│   │       ├── PasswordResetToken.cs
│   │       ├── Permission.cs
│   │       ├── RefreshToken.cs
│   │       ├── Role.cs
│   │       ├── RolePermission.cs
│   │       ├── UsageReport.cs
│   │       ├── User.cs
│   │       └── UserRole.cs
│   ├── Enums/
│   │   ├── BillingCycle.cs
│   │   ├── PermissionLevel.cs
│   │   ├── SubscriptionStatus.cs
│   │   └── TenantStatus.cs
│   └── Events/
│       ├── SubscriptionChangedEvent.cs
│       ├── TenantCreatedEvent.cs
│       ├── UserCreatedEvent.cs
│       └── UserLoggedInEvent.cs
├── Infrastructure/
│   ├── Authentication/
│   │   ├── PasswordHasher.cs
│   │   └── TokenService.cs
│   ├── BackgroundJobs/
│   │   └── HangfireJobService.cs
│   ├── Caching/
│   │   └── RedisCacheService.cs
│   ├── Email/
│   │   └── SmtpEmailService.cs
│   ├── FeatureFlags/
│   │   └── PlanFeatureFlagService.cs
│   ├── Payment/
│   │   └── NoOpPaymentService.cs
│   ├── Services/
│   │   ├── AuditLogService.cs
│   │   ├── CacheInvalidationService.cs
│   │   ├── CurrentTenantService.cs
│   │   ├── CurrentUserService.cs
│   │   ├── FileEmailTemplateService.cs
│   │   ├── LocalFileStorageService.cs
│   │   └── NotificationService.cs
│   └── DependencyInjection.cs
├── Persistence/
│   ├── Contexts/
│   │   ├── MasterDbContext.cs
│   │   └── TenantDbContext.cs
│   ├── DesignTime/
│   │   └── DesignTimeFactory.cs
│   ├── Interceptors/
│   │   ├── AuditableEntityInterceptor.cs
│   │   └── DomainEventDispatcherInterceptor.cs
│   ├── Repositories/
│   │   ├── MasterRepositories.cs
│   │   ├── TenantRepositories.cs
│   │   └── AdditionalTenantRepositories.cs
│   ├── Tenancy/
│   │   └── TenantConnectionResolver.cs
│   ├── UnitOfWork/
│   │   ├── MasterUnitOfWork.cs
│   │   └── TenantUnitOfWork.cs
│   └── DependencyInjection.cs
├── Shared/
│   ├── Configuration/
│   │   └── AppSettings.cs
│   ├── Constants/
│   │   └── AppConstants.cs
│   ├── Exceptions/
│   │   └── AppExceptions.cs
│   ├── Interfaces/
│   │   └── (service interfaces)
│   └── Models/
│       └── (Result, ApiResponse, PagedResult)
├── docker-compose.yml
├── Dockerfile
└── .env.example
```

---

## 3. Domain Layer

### 3.1 Base Entity

All entities inherit from `BaseEntity`:

```
Id: Guid (auto-generated)
CreatedAt: DateTime
UpdatedAt: DateTime?
CreatedBy: string?
UpdatedBy: string?
IsDeleted: bool (soft delete)
DomainEvents: List<DomainEvent> (transient, not persisted)
```

### 3.2 Master Entities

#### Plan

| Property | Type | Notes |
|---|---|---|
| `Name` | string | Unique |
| `Description` | string | |
| `Tier` | string | Free, Starter, Professional, Enterprise |
| `MonthlyPrice` | decimal | |
| `YearlyPrice` | decimal | |
| `MaxUsers` | int | |
| `MaxStorageBytes` | long | |
| `MaxApiCallsPerMonth` | int | |
| `TrialDays` | int | |
| `IsActive` | bool | |
| `FeatureFlagsJson` | string? | JSON dictionary |

#### Subscription

| Property | Type | Notes |
|---|---|---|
| `TenantId` | Guid | FK → Tenant |
| `PlanId` | Guid | FK → Plan |
| `Status` | SubscriptionStatus | Trial, Active, Cancelled, Expired, Suspended |
| `BillingCycle` | BillingCycle | Monthly, Yearly |
| `CurrentPrice` | decimal | |
| `Currency` | string | Default: "USD" |
| `StartDate` | DateTime | |
| `EndDate` | DateTime? | |
| `TrialEndDate` | DateTime? | |
| `CancelledAt` | DateTime? | |
| `ExternalSubscriptionId` | string? | Stripe subscription ID |

#### Tenant

| Property | Type | Notes |
|---|---|---|
| `Name` | string | |
| `Subdomain` | string | Unique, lowercase |
| `AdminEmail` | string | |
| `ConnectionString` | string | Tenant DB connection |
| `Status` | TenantStatus | PendingSetup, Active, Suspended, Deactivated |
| `LogoUrl` | string? | |
| `CustomDomain` | string? | |
| `Timezone` | string | Default: "UTC" |
| `Locale` | string | Default: "en-US" |

### 3.3 Tenant Entities

#### User

| Property | Type | Notes |
|---|---|---|
| `Email` | string | Unique per tenant |
| `PasswordHash` | string | PBKDF2 + SHA-512 |
| `FirstName` | string | |
| `LastName` | string | |
| `PhoneNumber` | string? | |
| `AvatarUrl` | string? | |
| `IsActive` | bool | |
| `IsEmailVerified` | bool | |
| `LastLoginAt` | DateTime? | |
| `FailedLoginAttempts` | int | |
| `LockoutEnd` | DateTime? | |

**Navigation:** `UserRoles`, `RefreshTokens`

#### Role

| Property | Type | Notes |
|---|---|---|
| `Name` | string | Unique per tenant |
| `Description` | string? | |
| `IsSystemRole` | bool | Cannot be deleted |

**Navigation:** `RolePermissions`, `UserRoles`

#### Permission

| Property | Type | Notes |
|---|---|---|
| `Key` | string | Unique (e.g., `users.read`) |
| `Name` | string | Display name |
| `Description` | string? | |
| `Level` | PermissionLevel | Page, Feature, Api |
| `Group` | string? | Grouping key (e.g., "Users") |

#### UserRole (Join Table)

`UserId` (Guid) + `RoleId` (Guid)

#### RolePermission (Join Table)

`RoleId` (Guid) + `PermissionId` (Guid)

#### RefreshToken

| Property | Type | Notes |
|---|---|---|
| `Token` | string | 64-byte Base64 random |
| `UserId` | Guid | FK → User |
| `ExpiresAt` | DateTime | Default: 7 days |
| `RevokedAt` | DateTime? | |
| `ReplacedByToken` | string? | Chain for rotation |
| `RevokedReason` | string? | |
| `CreatedByIp` | string | |
| `RevokedByIp` | string? | |
| `FamilyId` | Guid | Rotation family for reuse detection |
| `DeviceFingerprint` | string? | Client device identifier |

**Computed:** `IsExpired`, `IsRevoked`, `IsActive`

#### AuditLog

| Property | Type | Notes |
|---|---|---|
| `EntityName` | string | Table name |
| `EntityId` | string | Record ID |
| `Action` | string | Added, Modified, Deleted |
| `OldValues` | string? | JSON |
| `NewValues` | string? | JSON |
| `AffectedColumns` | string? | JSON array |
| `UserId` | Guid? | Who performed the action |
| `IpAddress` | string? | Client IP |

#### AppNotification

| Property | Type | Notes |
|---|---|---|
| `UserId` | Guid | Target user |
| `Title` | string | Notification title |
| `Message` | string | Notification body |
| `Type` | string | info, success, warning, error |
| `IsRead` | bool | Default: false |
| `ActionUrl` | string? | Deep link URL |
| `ReadAt` | DateTime? | When marked as read |

#### PasswordResetToken

| Property | Type | Notes |
|---|---|---|
| `UserId` | Guid | FK → User |
| `TokenHash` | string | SHA-256 hash of token |
| `ExpiresAt` | DateTime | Default: 1 hour |
| `IsUsed` | bool | |

**Computed:** `IsExpired` (ExpiresAt < UtcNow), `IsValid` (!IsUsed && !IsExpired)

#### EmailVerificationToken

| Property | Type | Notes |
|---|---|---|
| `UserId` | Guid | FK → User |
| `TokenHash` | string | SHA-256 hash of token |
| `ExpiresAt` | DateTime | Default: 24 hours |
| `IsUsed` | bool | |

**Computed:** `IsExpired`, `IsValid`

#### UsageReport

| Property | Type | Notes |
|---|---|---|
| `TenantId` | Guid | |
| `Year` | int | |
| `Month` | int | |
| `ApiCallCount` | long | |
| `UserCount` | int | |
| `StorageBytes` | long | |
| `RecordedAt` | DateTime | |

### 3.4 Domain Events

| Event | Trigger | Data |
|---|---|---|
| `UserCreatedEvent` | New user registered | UserId, Email, TenantId |
| `UserLoggedInEvent` | Successful login | UserId, Email, IpAddress, Timestamp |
| `TenantCreatedEvent` | New tenant registered | TenantId, Name, Subdomain, AdminEmail |
| `SubscriptionChangedEvent` | Plan/status change | TenantId, PlanName, Status, ChangeType |

### 3.5 Domain Event Handlers

| Handler | Event | Action |
|---|---|---|
| `UserCreatedEventHandler` | `UserCreatedEvent` | Sends welcome email, creates welcome notification |
| `UserLoggedInEventHandler` | `UserLoggedInEvent` | Logs login event, creates audit log |
| `SubscriptionChangedEventHandler` | `SubscriptionChangedEvent` | Sends notification email, creates in-app notification, invalidates caches |

Events are dispatched automatically via `DomainEventDispatcherInterceptor` after `SaveChanges()`.

---

## 4. Application Layer

### 4.1 Behaviors (MediatR Pipeline)

| Behavior | Order | Purpose |
|---|---|---|
| `ValidationBehavior` | 1 | Runs FluentValidation validators before handler |
| `TenantIsolationBehavior` | 2 | Validates TenantId in request matches current tenant |
| `LoggingBehavior` | 3 | Logs request/response with Serilog |
| `PerformanceBehavior` | 4 | Warns if >500ms, errors if >2000ms |
| `CachingBehavior` | 5 | Cache-aside for queries implementing `ICacheableQuery` |

### 4.2 Application Interfaces

| Interface | Purpose |
|---|---|
| `IAuditLogService` | Create and query audit log entries |
| `INotificationService` | Create, send, and manage in-app notifications |
| `IFileStorageService` | Upload, download, and delete files |
| `ICacheInvalidationService` | Invalidate cache entries by entity type/key |
| `IEmailTemplateService` | Load and render HTML email templates with placeholders |
| `ICacheableQuery` | Marker for queries that should be cached (with CacheKey, CacheDuration) |
| `ITransactionalCommand` | Marker for commands that need explicit transaction wrapping |
| `IRealtimeSender` | Abstraction for sending real-time messages (SignalR) |

### 4.3 Auth Features

| Feature | Type | Description |
|---|---|---|
| `LoginCommand` | Command | Email/password auth, returns tokens |
| `RegisterCommand` | Command | Create new user, return tokens |
| `RefreshTokenCommand` | Command | Rotate token pair |
| `RevokeTokenCommand` | Command | Revoke refresh token |
| `RevokeAccessTokenCommand` | Command | Blacklist JWT by jti in cache |
| `ForgotPasswordCommand` | Command | Generate reset token, send email |
| `ResetPasswordCommand` | Command | Validate token, update password |
| `ChangePasswordCommand` | Command | Verify current, set new password |
| `SendVerificationEmailCommand` | Command | Generate verification token, send email |
| `VerifyEmailCommand` | Command | Validate token, mark email verified |

### 4.4 Tenant Features

| Feature | Type | Description |
|---|---|---|
| `CreateTenantCommand` | Command | Register tenant, create DB, create admin |
| `GetTenantByIdQuery` | Query | Fetch tenant with subscription details |
| `ResolveTenantQuery` | Query | Resolve tenant by subdomain |

### 4.5 User Features

| Feature | Type | Description |
|---|---|---|
| `GetUsersQuery` | Query | Paginated user list with search |
| `GetUserByIdQuery` | Query | Single user with roles |
| `CreateUserCommand` | Command | Create user with optional roles |
| `UpdateUserCommand` | Command | Update user profile fields |
| `DeleteUserCommand` | Command | Soft delete user |
| `BulkDeleteUsersCommand` | Command | Soft delete multiple users |
| `AssignUserRolesCommand` | Command | Replace all roles for a user |
| `RemoveUserRoleCommand` | Command | Remove a single role |
| `LockUserCommand` | Command | Lock/unlock user account |

### 4.6 Role Features

| Feature | Type | Description |
|---|---|---|
| `GetRolesQuery` | Query | All roles with permissions |
| `GetRoleByIdQuery` | Query | Single role with permissions |
| `CreateRoleCommand` | Command | Create role with permissions |
| `UpdateRoleCommand` | Command | Update role name/description/permissions |
| `DeleteRoleCommand` | Command | Delete non-system role |

### 4.7 Permissions Feature

#### `GetPermissionsQuery`

Returns all system permissions (key, name, description, level, group).

### 4.8 Subscriptions Feature

| Feature | Type | Description |
|---|---|---|
| `GetPlansQuery` | Query | All active plans with pricing/features |
| `GetTenantSubscriptionsQuery` | Query | Subscriptions for a tenant |

### 4.9 Notifications Feature

| Feature | Type | Description |
|---|---|---|
| `GetNotificationsQuery` | Query | Paginated notifications for current user (filterable by read status, type) |
| `MarkNotificationReadCommand` | Command | Mark single notification as read |
| `MarkAllNotificationsReadCommand` | Command | Mark all user's notifications as read |
| `DeleteNotificationCommand` | Command | Delete single notification |
| `DeleteAllReadNotificationsCommand` | Command | Delete all read notifications |

### 4.10 Audit Feature

#### `GetAuditLogsQuery`

Paginated audit logs for the current tenant.

### 4.11 DTOs

```
AuthTokensDto
├── AccessToken: string
├── RefreshToken: string
├── AccessTokenExpires: DateTime
└── User: UserInfoDto
    ├── Id: Guid
    ├── Email: string
    ├── FirstName: string
    ├── LastName: string
    ├── Roles: List<string>
    └── Permissions: List<string>

TenantDto
├── Id, Name, Subdomain, AdminEmail
├── Status, LogoUrl, CustomDomain
└── CreatedAt

TenantDetailDto : TenantDto
├── Timezone, Locale
└── CurrentSubscription: SubscriptionSummaryDto

UserDto
├── Id, Email, FirstName, LastName
├── IsActive, LastLoginAt, CreatedAt
└── Roles: List<string>

RoleDto
├── Id, Name, Description, IsSystemRole
└── Permissions: List<string>

PermissionDto
├── Id, Key, Name, Description
├── Level, Group

PlanDto
├── Id, Name, Description, Tier
├── MonthlyPrice, YearlyPrice
├── MaxUsers, MaxStorageBytes, MaxApiCallsPerMonth
├── TrialDays
└── Features: Dictionary<string, bool>

SubscriptionDto
├── Id, TenantId, PlanName
├── Status, BillingCycle
├── CurrentPrice, Currency
├── StartDate, EndDate, TrialEndDate

NotificationDto
├── Id, Title, Message, Type
├── IsRead, ActionUrl, ReadAt, CreatedAt

AuditLogDto
├── Id, EntityName, EntityId, Action
├── Changes, PerformedBy, PerformedAt, IpAddress
```

---

## 5. Infrastructure Layer

Implements external-facing services and cross-cutting concerns.

### 5.1 Authentication

#### `TokenService`

- **Access Token:** JWT with claims: `sub` (userId), `jti` (unique token ID), `email`, `tenant_id`, `subdomain`, `roles`, `permissions`, `nbf` (not-before)
- **Refresh Token:** 64-byte cryptographically random Base64 string
- **Token Rotation:** Each refresh invalidates the old token and creates a new pair
- **Reuse Detection:** If a revoked refresh token is used, the entire token family (by `FamilyId`) is revoked

#### `PasswordHasher`

| Parameter | Value |
|---|---|
| Algorithm | PBKDF2 + SHA-512 |
| Iterations | 100,000 |
| Salt size | 16 bytes |
| Hash size | 32 bytes |
| Storage format | `{Base64(salt)}.{Base64(hash)}` |
| Comparison | Constant-time (timing-attack resistant) |

### 5.2 Services

#### `CurrentTenantService`

Scoped service holding the resolved tenant context per request. Set by `TenantResolutionMiddleware`.

```
TenantId: Guid?
Subdomain: string?
ConnectionString: string?
RateLimitPerMinute: int
SetTenant(tenantId, subdomain, connectionString, rateLimitPerMinute)
```

#### `CurrentUserService`

Extracts user identity from JWT claims in `HttpContext`:

```
UserId: Guid?
Email: string?
TenantId: Guid?
Roles: List<string>
Permissions: List<string>
```

#### `AuditLogService`

Creates audit log entries in the tenant database. Supports creating entries with entity name, entity ID, action type, old/new values, and performer info.

#### `NotificationService`

Creates in-app notifications and sends real-time notifications via `IRealtimeSender`. Used by domain event handlers and background jobs.

#### `CacheInvalidationService`

Invalidates cached data when entities are modified. Supports invalidation by entity type and specific key patterns.

#### `LocalFileStorageService`

Local filesystem-based file storage service. Stores files in `wwwroot/uploads/` with GUID-based filenames. Suitable for development; replace with blob storage for production.

#### `FileEmailTemplateService`

Loads HTML email templates from `API/EmailTemplates/` directory and performs `{{placeholder}}` substitution. Templates are loaded from disk and cached.

### 5.3 Email

SMTP-based email service with:
- SSL/TLS support (default port 587)
- HTML and plain text emails
- File attachments
- Template-based emails with placeholder substitution

### 5.4 Caching

Redis-based distributed cache (falls back to in-memory if Redis unavailable):

| Method | Description |
|---|---|
| `GetAsync<T>(key)` | Retrieve cached value |
| `SetAsync<T>(key, value, expiry)` | Store value with optional TTL |
| `RemoveAsync(key)` | Remove single entry |
| `RemoveByPrefixAsync(prefix)` | Bulk invalidation by key prefix |
| `GetOrSetAsync<T>(key, factory, expiry)` | Cache-aside pattern |

### 5.5 Background Jobs

Hangfire-based job processing with SQL Server persistence:

| Method | Description |
|---|---|
| `Enqueue<T>(action)` | Fire-and-forget job |
| `Schedule<T>(action, delay)` | Delayed job |
| `AddRecurring<T>(id, action, cron)` | Recurring job |
| `RemoveRecurring(id)` | Remove recurring job |

### 5.6 Feature Flags

Plan-based feature flag service:
- Reads flags from the tenant's plan `FeatureFlagsJson` property
- Cached for 15 minutes per tenant
- Returns `Dictionary<string, bool>` for all flags or single `bool` per key

### 5.7 Payment

Currently a **no-op stub** (`NoOpPaymentService`). Interface supports:
- Customer creation
- Subscription creation
- Subscription cancellation
- Subscription info retrieval
- Webhook handling (for Stripe signature verification flow)

Replace with a real provider (Stripe, Paddle, LemonSqueezy) for production.

---

## 6. Persistence Layer

### 6.1 Database Strategy

The application uses a **database-per-tenant** multi-tenancy model:

| Database | Purpose | DbContext |
|---|---|---|
| `SaaSForge_Master` | Tenants, Plans, Subscriptions | `MasterDbContext` |
| `SaaSForge_Tenant_{subdomain}` | Users, Roles, Permissions, Tokens, Audit, Notifications | `TenantDbContext` |
| `SaaSForge_Hangfire` | Background job queue | (Hangfire internal) |

### 6.2 MasterDbContext

**Tables:** `Tenants`, `Plans`, `Subscriptions`

- Plans are seeded with 4 default tiers (Free, Starter, Professional, Enterprise)
- No global soft-delete filter (Plans use hard delete)
- Unique index on `Tenant.Subdomain`

### 6.3 TenantDbContext

**Tables:** `Users`, `Roles`, `Permissions`, `UserRoles`, `RolePermissions`, `RefreshTokens`, `AuditLogs`, `AppNotifications`, `PasswordResetTokens`, `EmailVerificationTokens`, `UsageReports`

- **Global Query Filter:** `WHERE IsDeleted = false` on all entities (soft delete)
- **Connection:** Dynamically resolved per-request via `ICurrentTenantService`
- Seeded with 2 default roles and 12 system permissions
- Unique indices on `User.Email`, `Role.Name`, `Permission.Key`, `RefreshToken.Token`
- Additional indices on `AppNotification.UserId+IsRead`, `PasswordResetToken.UserId`, `EmailVerificationToken.UserId`, `UsageReport.TenantId+Year+Month`

### 6.4 Repositories

All repositories inherit from a generic `Repository<T, TContext>`:

```
GetByIdAsync(id) → T?
GetAllAsync() → List<T>
AddAsync(entity) → T
UpdateAsync(entity)          // Sets UpdatedAt
DeleteAsync(entity)          // Soft delete (IsDeleted = true)
Query() → IQueryable<T>     // For complex LINQ queries
```

**Master Repositories:**
- `MasterTenantRepository` — `GetBySubdomainAsync`, `SubdomainExistsAsync`
- `MasterPlanRepository` — `GetActivePlansAsync`
- `MasterSubscriptionRepository` — `GetActiveByTenantAsync`, `GetByTenantAsync`

**Tenant Repositories:**
- `TenantUserRepository` — `GetByEmailAsync`, `EmailExistsAsync`, `GetWithRolesAndPermissionsAsync`
- `TenantRoleRepository` — `GetByNameAsync`, `GetWithPermissionsAsync`
- `TenantPermissionRepository` — `GetByUserIdAsync`, `GetByKeyAsync`
- `TenantAuditLogRepository` — `GetByEntityAsync`
- `TenantNotificationRepository` — `GetByUserIdAsync`
- `TenantPasswordResetTokenRepository` — `GetByUserIdAsync`
- `TenantEmailVerificationTokenRepository` — `GetByUserIdAsync`
- `TenantRefreshTokenRepository` — `GetByFamilyIdAsync`
- `TenantUsageReportRepository` — `GetByTenantAndMonthAsync`

### 6.5 Unit of Work

**`IMasterUnitOfWork`:**
```
Tenants → IMasterTenantRepository
Plans → IMasterPlanRepository
Subscriptions → IMasterSubscriptionRepository
SaveChangesAsync()
```

**`ITenantUnitOfWork`:**
```
Users → ITenantUserRepository
Roles → ITenantRoleRepository
Permissions → ITenantPermissionRepository
AuditLogs → ITenantAuditLogRepository
Notifications → ITenantNotificationRepository
PasswordResetTokens → ITenantPasswordResetTokenRepository
EmailVerificationTokens → ITenantEmailVerificationTokenRepository
RefreshTokens → ITenantRefreshTokenRepository
UsageReports → ITenantUsageReportRepository
SaveChangesAsync()
```

Repositories are lazy-loaded on first access.

### 6.6 Interceptors

#### `AuditableEntityInterceptor`

Intercepts all `SaveChanges()` calls on `TenantDbContext`:
- **Added entities:** Sets `CreatedBy` from current user
- **Modified entities:** Sets `UpdatedAt` and `UpdatedBy`
- **All changes:** Creates `AuditLog` entries with old/new value JSON diffs

#### `DomainEventDispatcherInterceptor`

Intercepts `SaveChanges()` on `TenantDbContext`:
- Collects all `DomainEvents` from tracked entities
- After successful save, publishes each event via MediatR as `DomainEventNotification<T>`
- Clears domain events from entities after dispatch
- Ensures events are published only after data is persisted

### 6.7 Tenant Connection Resolver

| Step | Action |
|---|---|
| 1 | Receive subdomain from middleware |
| 2 | Check cache for `tenant:conn:{subdomain}` |
| 3 | If miss, query `MasterDbContext` for active tenant |
| 4 | Return `TenantInfo` (tenantId, subdomain, connectionString, planName, rateLimits, featureFlags) |
| 5 | Cache for 5 minutes |

---

## 7. Shared Layer

### 7.1 Configuration Classes

| Class | Key Properties |
|---|---|
| `JwtSettings` | `Secret` (Required, MinLength 64), `Issuer`, `Audience`, `AccessTokenExpirationMinutes` (15), `RefreshTokenExpirationDays` (7) |
| `EmailSettings` | `SmtpHost`, `SmtpPort` (587), `SmtpUsername`, `SmtpPassword`, `UseSsl`, `FromEmail`, `FromName` |
| `RedisSettings` | `ConnectionString` ("localhost:6379"), `InstanceName` ("SaaSForge:") |
| `HangfireSettings` | `ConnectionString`, `DashboardPath` ("/hangfire"), `Username`, `Password` |
| `CorsSettings` | `AllowedOrigins` (list of allowed CORS origins) |
| `PerformanceSettings` | `WarningThresholdMs` (500), `ErrorThresholdMs` (2000) |

### 7.2 Constants (`AppConstants`)

**Cache Keys:**
```
tenant:conn:{subdomain}      — Tenant connection string
tenant:info:{subdomain}      — Tenant info
perm:{userId}                — User permissions
ff:{tenantId}                — Feature flags
plan:{planId}                — Plan details
plan:all                     — All plans
jwt:blacklist:{jti}          — Blacklisted JWT token
```

**Cache TTLs:**

| Key | Duration |
|---|---|
| Tenant connection | 5 minutes |
| User permissions | 10 minutes |
| L1 permission cache | 2 minutes |
| Feature flags | 15 minutes |
| Plans | 1 hour |

**Built-in Roles:** `SuperAdmin`, `TenantAdmin`, `User`

**Custom Headers:** `X-Tenant-Id`, `X-Tenant-Subdomain`, `X-Correlation-Id`, `X-Request-Id`, `X-Pagination`

**Custom JWT Claims:** `tenant_id`, `subdomain`, `permissions`, `sub` (userId)

**Notification Types:** `Info`, `Success`, `Warning`, `Error`, `System`

### 7.3 Exception Hierarchy

```
AppException (base, 400)
├── NotFoundException (404)         — "Entity 'X' with key 'Y' was not found"
├── UnauthorizedException (401)     — "Unauthorized"
├── ForbiddenException (403)        — "You do not have permission..."
├── ConflictException (409)         — e.g., "Email already registered"
├── ValidationException (422)       — List<string> of validation errors
└── TenantResolutionException (400) — "Unable to resolve tenant"
```

### 7.4 Response Models

#### `Result<T>` / `Result`

Internal result wrapper for handler → controller communication:

```
IsSuccess: bool
Data: T?
Error: string?
StatusCode: int
Errors: List<string>
```

#### `ApiResponse<T>`

Standardized HTTP response envelope:

```json
{
  "success": true|false,
  "data": { ... } | null,
  "message": "string" | null,
  "errors": ["..."] | null,
  "timestamp": "2026-04-10T12:00:00Z"
}
```

#### `PagedResult<T>`

```
Items: List<T>
TotalCount: int
PageNumber: int
PageSize: int
TotalPages: int        (computed)
HasPrevious: bool      (computed)
HasNext: bool          (computed)
```

---

## 8. API Layer

### 8.1 Startup (`Program.cs`)

**Registration order:**
1. Serilog logging (console + file, structured, enriched with correlation IDs)
2. Application services (MediatR, validators, behaviors)
3. Infrastructure services (JWT, cache, email, payment, Hangfire)
4. Persistence services (DbContexts, repositories, UoW)
5. API versioning (v1.0)
6. Swagger with JWT bearer auth
7. CORS policy (configurable origins, restricted methods/headers)
8. Native rate limiting (fixed-window policies)
9. Response compression (Brotli + Gzip for HTTPS)
10. SignalR (with optional Redis backplane)
11. Health checks (SQL Server + Redis)

**Middleware pipeline:**
1. `CorrelationIdMiddleware` — Generates/propagates correlation + request IDs
2. `SecurityHeadersMiddleware` — Adds security response headers
3. `GlobalExceptionMiddleware` — Catches exceptions → structured error responses
4. Response Compression
5. Swagger (development only)
6. HTTPS redirection
7. CORS
8. Rate Limiter
9. Authentication
10. `JwtBlacklistMiddleware` — Rejects blacklisted JWT tokens
11. `TenantResolutionMiddleware` — Resolves tenant context
12. Authorization
13. Endpoint mapping (controllers, SignalR hub, health check, Hangfire)

**Recurring jobs registered at startup:**
- `cleanup-expired-tokens` — Every 6 hours
- `check-subscription-expirations` — Daily at 8:00 AM UTC
- `generate-usage-reports` — 1st of every month

### 8.2 BaseApiController

All controllers inherit from this base:

```
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Produces("application/json")]
```

Provides:
- `Mediator` — Send CQRS commands/queries
- `HandleResult<T>(result)` — Maps `Result<T>` to HTTP responses with `ApiResponse<T>`
- `IpAddress` — Client IP (checks `X-Forwarded-For` header first)

### 8.3 Middleware

#### `CorrelationIdMiddleware`

Reads or generates a `X-Correlation-Id` from request headers. Assigns a unique `X-Request-Id`. Both values are:
- Set on `HttpContext.Items` for downstream access
- Added to response headers for client-side tracing
- Pushed into Serilog `LogContext` for structured log correlation

#### `SecurityHeadersMiddleware`

Adds security headers to all responses:

| Header | Value |
|---|---|
| `X-Content-Type-Options` | `nosniff` |
| `X-Frame-Options` | `DENY` |
| `X-XSS-Protection` | `1; mode=block` |
| `Referrer-Policy` | `strict-origin-when-cross-origin` |
| `Permissions-Policy` | `accelerometer=(), camera=(), geolocation=(), gyroscope=(), magnetometer=(), microphone=(), payment=(), usb=()` |
| `Content-Security-Policy` | `default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'` |

Removes: `Server`, `X-Powered-By`, `X-AspNet-Version`

#### `GlobalExceptionMiddleware`

Catches all unhandled exceptions and returns structured `ApiResponse`:

| Exception Type | HTTP Status |
|---|---|
| `ValidationException` | 422 |
| `NotFoundException` | 404 |
| `UnauthorizedException` | 401 |
| `ForbiddenException` | 403 |
| `ConflictException` | 409 |
| `TenantResolutionException` | 400 |
| *(any other)* | 500 |

Logs all exceptions with Serilog. In production, internal error details are hidden.

#### `JwtBlacklistMiddleware`

Checks if the authenticated user's JWT (by `jti` claim) is blacklisted in the cache. Returns `401 Unauthorized` with "Token has been revoked" message if the token is blacklisted.

#### `TenantResolutionMiddleware`

Resolves tenant context before request processing:

| Priority | Strategy | Source |
|---|---|---|
| 1 | JWT Claims | `subdomain` claim from access token |
| 2 | HTTP Header | `X-Tenant-Subdomain` header |
| 3 | Host Subdomain | First segment of `Host` header (e.g., `acme.saasforge.com`) |

**Excluded paths** (no tenant resolution required):
- `POST /api/v1/tenants/register`
- `GET /api/v1/plans`
- `/health`
- `/hangfire`
- `/swagger`
- `/hubs`

### 8.4 SignalR Real-Time Sender

`SignalRRealtimeSender` implements `IRealtimeSender` and bridges the Application layer to the SignalR `NotificationHub`. This abstraction prevents circular dependencies between Infrastructure (which creates notifications) and the API layer (which owns the hub).

### 8.5 Email Templates

9 pre-built HTML email templates in `API/EmailTemplates/`:

| Template | Use Case | Key Placeholders |
|---|---|---|
| `Welcome.html` | New user registration | `{{FirstName}}`, `{{TenantName}}` |
| `PasswordReset.html` | Password reset request | `{{FirstName}}`, `{{ResetLink}}`, `{{ExpiryHours}}` |
| `PasswordChanged.html` | Password change confirmation | `{{FirstName}}`, `{{DateTime}}` |
| `EmailVerification.html` | Email address verification | `{{FirstName}}`, `{{VerificationLink}}` |
| `TenantCreated.html` | New tenant onboarding | `{{TenantName}}`, `{{Subdomain}}`, `{{AdminEmail}}` |
| `SubscriptionUpdated.html` | Plan change notification | `{{TenantName}}`, `{{PlanName}}`, `{{Status}}` |
| `SubscriptionExpiring.html` | Expiry warning | `{{TenantName}}`, `{{PlanName}}`, `{{ExpiryDate}}` |
| `AccountLocked.html` | Account lockout notice | `{{FirstName}}`, `{{LockoutReason}}`, `{{UnlockTime}}` |
| `UserInvitation.html` | User invitation | `{{FirstName}}`, `{{TenantName}}`, `{{InviteLink}}` |

Templates use `{{placeholder}}` syntax and are rendered by `FileEmailTemplateService`.

---

## 9. Multi-Tenancy

### 9.1 Strategy: Database-per-Tenant

Each tenant gets its own SQL Server database, providing:
- **Complete data isolation** between tenants
- **Independent schema migrations** per tenant
- **Per-tenant backup and restore** capability
- **Compliance** with data residency requirements

### 9.2 Tenant Lifecycle

```
1. POST /api/v1/tenants/register
   ├── Create Tenant record in master DB (status: PendingSetup)
   ├── Generate connection string for tenant DB
   ├── Create trial subscription
   └── Activate tenant (status: Active)

2. Subsequent requests:
   ├── Middleware resolves subdomain → tenant
   ├── TenantConnectionResolver fetches connection string (cached 5 min)
   ├── CurrentTenantService holds context for request lifetime
   └── TenantDbContext uses resolved connection string
```

### 9.3 Tenant Resolution Flow

```
Request arrives
    │
    ├── Is path excluded? ──→ Skip resolution
    │
    ├── Has JWT with subdomain claim? ──→ Use claim
    │
    ├── Has X-Tenant-Subdomain header? ──→ Use header
    │
    ├── Has subdomain in Host? ──→ Extract subdomain
    │
    └── None found ──→ 400 TenantResolutionException
         │
         ▼
    Resolve connection string from master DB (cached)
         │
         ▼
    Set CurrentTenantService context
         │
         ▼
    TenantDbContext uses tenant's connection string
```

---

## 10. Authentication & Authorization

### 10.1 JWT Access Tokens

| Claim | Value |
|---|---|
| `sub` | User ID (GUID) |
| `jti` | Unique token ID (for blacklisting) |
| `email` | User email |
| `tenant_id` | Tenant ID (GUID) |
| `subdomain` | Tenant subdomain |
| `roles` | Comma-separated role names |
| `permissions` | Comma-separated permission keys |
| `nbf` | Not-before timestamp |

**Lifetime:** 15 minutes (configurable)

### 10.2 Refresh Tokens

- **Format:** 64-byte Base64 random string
- **Lifetime:** 7 days (configurable)
- **Storage:** Database (`RefreshTokens` table in tenant DB)
- **Rotation:** Each refresh creates a new token and revokes the old one
- **Family Tracking:** `FamilyId` groups all tokens in a rotation chain
- **Reuse Detection:** If a revoked token is used, the entire family chain is revoked (indicates stolen token)
- **Device Fingerprint:** Optional `DeviceFingerprint` field for device-aware token management

### 10.3 Access Token Blacklisting

- Revoked access tokens are stored in cache with key `jwt:blacklist:{jti}`
- TTL matches the token's remaining lifetime
- `JwtBlacklistMiddleware` checks the cache on every authenticated request
- Used for immediate logout without waiting for token expiry

### 10.4 Auth Flow

```
┌─────────┐         ┌──────────┐         ┌──────────┐
│  Client  │         │   API    │         │    DB    │
└────┬─────┘         └────┬─────┘         └────┬─────┘
     │  POST /auth/login  │                    │
     │───────────────────>│  Verify password   │
     │                    │───────────────────>│
     │                    │<───────────────────│
     │  { accessToken,    │  Generate tokens   │
     │    refreshToken }  │───────────────────>│
     │<───────────────────│                    │
     │                    │                    │
     │  GET /users        │                    │
     │  [Bearer token]    │                    │
     │───────────────────>│  Validate JWT      │
     │                    │  Check blacklist   │
     │                    │  Resolve tenant    │
     │  { data }          │───────────────────>│
     │<───────────────────│                    │
     │                    │                    │
     │  POST /auth/       │                    │
     │  refresh-token     │  Rotate tokens     │
     │───────────────────>│───────────────────>│
     │  { new tokens }    │                    │
     │<───────────────────│                    │
```

### 10.5 Account Lockout

- **Max failed attempts:** 5
- **Lockout duration:** 15 minutes
- **Reset:** On successful login
- **Manual lock/unlock:** Via `PATCH /api/v1/users/{id}/lock`

### 10.6 Password Reset Flow

```
1. POST /auth/forgot-password { email }
   ├── Generate random token
   ├── Hash with SHA-256, store in PasswordResetTokens (1hr expiry)
   └── Send PasswordReset email template with reset link

2. POST /auth/reset-password { token, newPassword, confirmPassword }
   ├── Hash provided token with SHA-256
   ├── Find matching, valid (not used, not expired) token
   ├── Update user password
   └── Mark token as used
```

### 10.7 Email Verification Flow

```
1. POST /auth/send-verification-email (authenticated)
   ├── Generate random token
   ├── Hash with SHA-256, store in EmailVerificationTokens (24hr expiry)
   └── Send EmailVerification email template with link

2. GET /auth/verify-email?token={token}
   ├── Hash provided token with SHA-256
   ├── Find matching, valid token
   ├── Set user.IsEmailVerified = true
   └── Mark token as used
```

---

## 11. API Endpoints Reference

**Base URL:** `https://localhost:7001/api/v1` (Development)

### Auth Endpoints

| Method | Route | Auth | Description |
|---|---|---|---|
| POST | `/auth/login` | No | Login with email/password |
| POST | `/auth/register` | No | Register new user |
| POST | `/auth/refresh-token` | No | Refresh token pair |
| POST | `/auth/revoke-token` | Yes | Revoke refresh token |
| POST | `/auth/revoke-access-token` | Yes | Blacklist access token |
| POST | `/auth/forgot-password` | No | Request password reset |
| POST | `/auth/reset-password` | No | Reset password with token |
| POST | `/auth/change-password` | Yes | Change authenticated user's password |
| POST | `/auth/send-verification-email` | Yes | Send verification email |
| GET | `/auth/verify-email?token=` | No | Verify email address |

### Tenant Endpoints

| Method | Route | Auth | Description |
|---|---|---|---|
| GET | `/tenants/resolve?subdomain=` | No | Resolve tenant by subdomain |
| POST | `/tenants/register` | No | Register new tenant |
| GET | `/tenants/{id}` | Yes | Get tenant details |

### User Endpoints

| Method | Route | Auth | Description |
|---|---|---|---|
| GET | `/users` | Yes | List users (paginated, searchable) |
| GET | `/users/{userId}` | Yes | Get user by ID |
| POST | `/users` | Yes | Create user |
| PUT | `/users/{userId}` | Yes | Update user |
| DELETE | `/users/{userId}` | Yes | Soft delete user |
| DELETE | `/users/bulk` | Yes | Bulk delete users |
| PUT | `/users/{userId}/roles` | Yes | Set user roles |
| POST | `/users/{userId}/roles/{roleId}` | Yes | Assign role to user |
| DELETE | `/users/{userId}/roles/{roleId}` | Yes | Remove role from user |
| PATCH | `/users/{userId}/lock` | Yes | Lock/unlock user |

### Role Endpoints

| Method | Route | Auth | Description |
|---|---|---|---|
| GET | `/roles` | Yes | List all roles |
| GET | `/roles/{roleId}` | Yes | Get role by ID |
| POST | `/roles` | Yes | Create role |
| PUT | `/roles/{roleId}` | Yes | Update role |
| DELETE | `/roles/{roleId}` | Yes | Delete role |

### Permission Endpoints

| Method | Route | Auth | Description |
|---|---|---|---|
| GET | `/permissions` | Yes | List all permissions |

### Subscription Endpoints

| Method | Route | Auth | Description |
|---|---|---|---|
| GET | `/subscriptions/plans` | No | List available plans |
| GET | `/subscriptions/tenant/{tenantId}` | Yes | Get tenant subscriptions |
| POST | `/subscriptions/webhook` | No* | Stripe webhook |

### Notification Endpoints

| Method | Route | Auth | Description |
|---|---|---|---|
| GET | `/notifications` | Yes | List notifications (paginated, filterable) |
| PATCH | `/notifications/{id}/read` | Yes | Mark notification as read |
| PATCH | `/notifications/read-all` | Yes | Mark all as read |
| DELETE | `/notifications/{id}` | Yes | Delete notification |
| DELETE | `/notifications/all-read` | Yes | Delete all read notifications |

### Audit Endpoints

| Method | Route | Auth | Description |
|---|---|---|---|
| GET | `/audit` | Yes | Get audit logs (paginated) |

### Utility Endpoints

| Endpoint | Description |
|---|---|
| `GET /health` | Health check (returns 200 if healthy) |
| `GET /swagger` | Swagger UI (Development only) |
| `/hangfire` | Hangfire dashboard (authenticated) |

> *Stripe webhook uses signature verification instead of JWT auth.

---

## 12. SignalR Real-Time Notifications

**Hub URL:** `wss://localhost:7001/hubs/notifications`  
**Auth:** Bearer Token required

### Connection Limits

| Setting | Value |
|---|---|
| Max message size | 32 KB |
| Keep-alive interval | 15 seconds |
| Client timeout | 30 seconds |
| Backplane | Optional Redis (via `SignalR:UseRedisBackplane` config) |

### Groups

| Group Pattern | Purpose |
|---|---|
| `tenant:{tenantId}` | All users in a tenant |
| `user:{userId}` | Specific user |

### Client Methods

| Method | Payload | Use Case |
|---|---|---|
| `ReceiveNotification` | `NotificationMessage` | General notifications |
| `SubscriptionUpdated` | `SubscriptionUpdateMessage` | Plan/billing changes |
| `SystemAlert` | `AlertMessage` | System-wide alerts |

### Connection

```javascript
const connection = new signalR.HubConnectionBuilder()
  .withUrl("https://localhost:7001/hubs/notifications", {
    accessTokenFactory: () => accessToken
  })
  .withAutomaticReconnect()
  .build();

connection.on("ReceiveNotification", (message) => {
  console.log(message);
});

await connection.start();
```

### Hub Security

- Connection validation: JWT claims are verified on connect
- User/tenant group assignment is automatic based on JWT claims
- Structured logging for all connect/disconnect events
- Message size is limited to prevent abuse

---

## 13. Background Jobs

Powered by **Hangfire** with SQL Server storage.

### Recurring Jobs

| Job ID | Schedule | Purpose |
|---|---|---|
| `cleanup-expired-tokens` | Every 6 hours (`0 */6 * * *`) | Removes expired refresh tokens from all tenant databases |
| `check-subscription-expirations` | Daily 8:00 AM (`0 8 * * *`) | Checks for expiring subscriptions, sends notifications |
| `generate-usage-reports` | 1st of month (`0 0 1 * *`) | Aggregates API usage and storage metrics per tenant |

### Dashboard

- **URL:** `/hangfire`
- **Auth:** Basic authentication (username/password from `HangfireSettings`)

---

## 14. Caching Strategy

### Cache Hierarchy

| Data | Key Pattern | TTL | Invalidation |
|---|---|---|---|
| Tenant connections | `tenant:conn:{subdomain}` | 5 min | On tenant update |
| Tenant info | `tenant:info:{subdomain}` | 5 min | On tenant update |
| User permissions | `perm:{userId}` | 10 min | On role/permission change |
| L1 permission cache | (in-memory) | 2 min | Auto-expire |
| Feature flags | `ff:{tenantId}` | 15 min | On plan change |
| Plans | `plan:{planId}` / `plan:all` | 1 hour | On plan update |
| JWT blacklist | `jwt:blacklist:{jti}` | Token remaining TTL | Auto-expire |

### Implementation

- **Primary:** Redis (`StackExchange.Redis`)
- **Fallback:** In-memory distributed cache
- **Serialization:** System.Text.Json with camelCase naming
- **Prefix:** All keys prefixed with `SaaSForge:` (configurable)

### CachingBehavior

Queries that implement `ICacheableQuery` are automatically cached:
- Returns cached result if available
- Executes query and caches result on miss
- Configurable cache duration per query

---

## 15. Feature Flags

Feature flags are **plan-based**, stored as JSON in the `Plan.FeatureFlagsJson` column.

### Example Feature Flags by Plan

| Feature | Free | Starter | Professional | Enterprise |
|---|---|---|---|---|
| `analytics` | ❌ | ✅ | ✅ | ✅ |
| `export` | ❌ | ✅ | ✅ | ✅ |
| `sso` | ❌ | ❌ | ✅ | ✅ |
| `api_access` | ✅ | ✅ | ✅ | ✅ |
| `custom_branding` | ❌ | ❌ | ❌ | ✅ |
| `priority_support` | ❌ | ❌ | ❌ | ✅ |

### Usage

```csharp
var isEnabled = await _featureFlagService.IsEnabledAsync("sso", tenantId);
var allFlags = await _featureFlagService.GetAllFlagsAsync(tenantId);
```

---

## 16. Email Service

### Configuration

| Setting | Default |
|---|---|
| SMTP Host | *(requires configuration)* |
| SMTP Port | 587 |
| SSL | Enabled |
| From Address | `noreply@saasforge.com` |
| From Name | `SaaS Forge` |

### Capabilities

- HTML and plain text emails
- File attachments (any content type)
- Template-based emails with `{{placeholder}}` substitution
- Async sending with cancellation token support

### Email Templates

9 built-in templates (see [Section 8.5](#85-email-templates)):
- Welcome, PasswordReset, PasswordChanged, EmailVerification
- TenantCreated, SubscriptionUpdated, SubscriptionExpiring
- AccountLocked, UserInvitation

Templates are stored as HTML files in `API/EmailTemplates/` and loaded by `FileEmailTemplateService`.

---

## 17. Payment Integration

### Current State

The payment service uses a **no-op stub** (`NoOpPaymentService`) that returns dummy success results. This is intentional for development and testing.

### Interface

| Method | Purpose |
|---|---|
| `CreateCustomerAsync` | Create customer in payment provider |
| `CreateSubscriptionAsync` | Start a subscription |
| `CancelSubscriptionAsync` | Cancel (immediate or end-of-period) |
| `GetSubscriptionAsync` | Fetch subscription details |
| `HandleWebhookAsync` | Process payment provider webhooks |

### Production Integration

Replace `NoOpPaymentService` with a real implementation (e.g., `StripePaymentService`) in `Infrastructure/DependencyInjection.cs`.

The webhook endpoint at `POST /api/v1/subscriptions/webhook` already reads the `Stripe-Signature` header for verification.

---

## 18. Error Handling

### Exception → HTTP Status Mapping

| Exception | Status | Response |
|---|---|---|
| `ValidationException` | 422 | `{ "success": false, "errors": ["Field1 required", "..."] }` |
| `NotFoundException` | 404 | `{ "success": false, "message": "Entity 'User' (id) not found" }` |
| `UnauthorizedException` | 401 | `{ "success": false, "message": "Unauthorized" }` |
| `ForbiddenException` | 403 | `{ "success": false, "message": "Insufficient permissions" }` |
| `ConflictException` | 409 | `{ "success": false, "message": "Email already registered" }` |
| `TenantResolutionException` | 400 | `{ "success": false, "message": "Unable to resolve tenant" }` |
| *(unhandled)* | 500 | `{ "success": false, "message": "An unexpected error occurred" }` |

All error responses follow the standard `ApiResponse<T>` envelope with a `timestamp`.

### Rate Limiting

| Policy | Scope | Limit | Window |
|---|---|---|---|
| `fixed` | General API | 100 req/min | Fixed window, per IP |
| `auth` | Auth endpoints | 10 req/min | Fixed window, per IP |
| Global | All endpoints | 200 req/min | Partitioned by IP |

Returns `429 Too Many Requests` with `Retry-After` header when exceeded.

---

## 19. Configuration Reference

### `appsettings.json`

```jsonc
{
  "ConnectionStrings": {
    "MasterDatabase": "Server=.;Database=SaaSForge_Master;...",
    "HangfireDatabase": "Server=.;Database=SaaSForge_Hangfire;..."
  },
  "JwtSettings": {
    "Secret": "<min 64 character secret>",
    "Issuer": "SaaSForge",
    "Audience": "SaaSForgeClient",
    "AccessTokenExpirationMinutes": 15,
    "RefreshTokenExpirationDays": 7
  },
  "EmailSettings": {
    "SmtpHost": "smtp.example.com",
    "SmtpPort": 587,
    "SmtpUsername": "",
    "SmtpPassword": "",
    "UseSsl": true,
    "FromEmail": "noreply@saasforge.com",
    "FromName": "SaaS Forge"
  },
  "RedisSettings": {
    "ConnectionString": "localhost:6379",
    "InstanceName": "SaaSForge:"
  },
  "HangfireSettings": {
    "DashboardPath": "/hangfire",
    "Username": "admin",
    "Password": "<set in production>"
  },
  "CorsSettings": {
    "AllowedOrigins": [
      "http://localhost:3000",
      "https://localhost:3000"
    ]
  },
  "PerformanceSettings": {
    "WarningThresholdMs": 500,
    "ErrorThresholdMs": 2000
  },
  "SignalR": {
    "UseRedisBackplane": false
  }
}
```

> **Note:** The native .NET rate limiter is configured in code (`Program.cs`), not in `appsettings.json`. Rate limiting policies: `fixed` (100 req/min), `auth` (10 req/min), global (200 req/min per IP).

---

## 20. Deployment

### Docker

The project includes production-ready Docker configuration:

**`Dockerfile`** — Multi-stage build:
```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
EXPOSE 8080 8081

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
# Restore, build, publish solution

FROM base AS final
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "SaaSForge.Api.dll"]
```

**`docker-compose.yml`** — Full stack:

| Service | Image | Port | Purpose |
|---|---|---|---|
| `api` | Custom (Dockerfile) | 8080:8080, 8081:8081 | SaaS Forge API |
| `sqlserver` | SQL Server 2022 | 1433:1433 | Master + tenant databases |
| `redis` | Redis 7 Alpine | 6379:6379 | Distributed cache |

**`.env.example`** — Environment variable template for secrets.

### Prerequisites

| Service | Required | Purpose |
|---|---|---|
| SQL Server | Yes | Master DB, tenant DBs, Hangfire |
| Redis | Recommended | Distributed caching, JWT blacklist (falls back to in-memory) |
| SMTP Server | Optional | Email notifications |

### Environment Variables

Override `appsettings.json` values using environment variables:

```
ConnectionStrings__MasterDatabase=Server=...
ConnectionStrings__HangfireDatabase=Server=...
JwtSettings__Secret=your-production-secret-min-64-chars
EmailSettings__SmtpHost=smtp.sendgrid.net
RedisSettings__ConnectionString=redis-host:6379
CorsSettings__AllowedOrigins__0=https://app.yourdomain.com
```

### Health Check

`GET /health` — Returns `200 OK` when the application and its dependencies (SQL Server, Redis) are healthy.

### Production Checklist

- [ ] Set strong `JwtSettings:Secret` (min 64 characters)
- [ ] Configure CORS allowed origins for your domain
- [ ] Set up SMTP credentials for email service
- [ ] Configure Redis connection string
- [ ] Set Hangfire dashboard password
- [ ] Replace `NoOpPaymentService` with real provider
- [ ] Replace `LocalFileStorageService` with blob storage
- [ ] Enable Redis backplane for SignalR if running multiple instances
- [ ] Configure SSL certificates
- [ ] Set up database backups

---

> **End of Documentation**
