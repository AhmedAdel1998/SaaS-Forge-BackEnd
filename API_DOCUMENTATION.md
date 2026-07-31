# SaaS Forge API Documentation

> **Base URL:** `https://localhost:7001/api/v1` (Development)  
> **API Version:** v1  
> **Content-Type:** `application/json`  
> **Last Updated:** April 13, 2026

---

## Table of Contents

1. [Overview](#overview)
2. [Authentication](#authentication)
3. [Tenant Resolution (Multi-Tenancy)](#tenant-resolution)
4. [Standard Response Format](#standard-response-format)
5. [Error Handling](#error-handling)
6. [Rate Limiting](#rate-limiting)
7. [API Endpoints](#api-endpoints)
   - [Auth](#1-auth)
   - [Tenants](#2-tenants)
   - [Users](#3-users)
   - [Roles](#4-roles)
   - [Permissions](#5-permissions)
   - [Subscriptions](#6-subscriptions)
   - [Notifications](#7-notifications)
   - [Audit](#8-audit)
8. [SignalR (Real-Time Notifications)](#signalr-real-time-notifications)
9. [Health Check](#health-check)
10. [TypeScript Interfaces](#typescript-interfaces)
11. [Quick Reference — All Endpoints](#quick-reference--all-endpoints)

---

## Overview

SaaS Forge is a multi-tenant SaaS backend API built with .NET 9, using JWT authentication, API versioning, and subdomain-based tenant resolution.

| Feature            | Detail                                      |
| ------------------ | ------------------------------------------- |
| Framework          | ASP.NET Core 9                              |
| Auth               | JWT Bearer Tokens (Access + Refresh)        |
| Multi-Tenancy      | Subdomain-based with DB-per-tenant          |
| Real-Time          | SignalR (with optional Redis backplane)      |
| Background Jobs    | Hangfire                                    |
| Caching            | Redis                                       |
| Rate Limiting      | Native .NET fixed-window rate limiter       |
| Response Compression | Brotli + Gzip (HTTPS)                     |
| API Versioning     | URL-based (`/api/v1/...`)                   |
| Docs               | Swagger at `/swagger` (Development)         |

---

## Authentication

All protected endpoints require a **JWT Bearer token** in the `Authorization` header.

```
Authorization: Bearer <access_token>
```

### Token Lifecycle

| Token          | Expiration | Storage Recommendation     |
| -------------- | ---------- | -------------------------- |
| Access Token   | 15 minutes | Memory / short-lived store |
| Refresh Token  | 7 days     | HttpOnly cookie or secure storage |

### JWT Claims

| Claim | Value |
|-------|-------|
| `sub` | User ID (GUID) |
| `jti` | Unique token ID (for blacklisting) |
| `email` | User email |
| `tenant_id` | Tenant ID (GUID) |
| `subdomain` | Tenant subdomain |
| `roles` | Comma-separated role names |
| `permissions` | Comma-separated permission keys |
| `nbf` | Not-before timestamp |

### Auth Flow

```
1. POST /api/v1/auth/login         → Get accessToken + refreshToken
2. Use accessToken in Authorization header for all protected requests
3. When accessToken expires (401), call POST /api/v1/auth/refresh-token
4. On logout, call POST /api/v1/auth/revoke-token
5. Optionally blacklist access token: POST /api/v1/auth/revoke-access-token
```

---

## Tenant Resolution

The API uses multi-tenant architecture. After authentication, the tenant is resolved automatically. For unauthenticated or cross-tenant requests, provide the tenant context using one of these strategies (in priority order):

| Priority | Strategy         | How to Provide                                    |
| -------- | ---------------- | ------------------------------------------------- |
| 1        | JWT Claims       | Automatic from `tenant_id` & `subdomain` claims   |
| 2        | HTTP Header      | `X-Tenant-Subdomain: acme`                        |
| 3        | Host Subdomain   | `https://acme.saasforge.com/api/v1/...`           |

### Paths Excluded from Tenant Resolution

These paths do **not** require tenant context:

- `POST /api/v1/tenants/register`
- `GET /api/v1/plans`
- `/health`
- `/hangfire`
- `/swagger`
- `/hubs`

---

## Standard Response Format

### Success Response

```json
{
  "success": true,
  "data": { ... },
  "message": null,
  "errors": null,
  "timestamp": "2026-04-10T12:00:00Z"
}
```

### Success Response (no data)

```json
{
  "success": true
}
```

### Error Response

```json
{
  "success": false,
  "data": null,
  "message": "Error description",
  "errors": [
    "Detailed error message 1",
    "Detailed error message 2"
  ],
  "timestamp": "2026-04-10T12:00:00Z"
}
```

### Correlation Headers

All responses include correlation headers for tracing:

| Header | Description |
|--------|-------------|
| `X-Correlation-Id` | Unique request correlation ID (passed through or generated) |
| `X-Request-Id` | Server-assigned request ID |

---

## Error Handling

The API uses standard HTTP status codes with structured error responses:

| Status Code | Meaning                    | Typical Cause                           |
| ----------- | -------------------------- | --------------------------------------- |
| 200         | OK                         | Successful request                      |
| 201         | Created                    | Resource successfully created           |
| 400         | Bad Request                | Invalid tenant / malformed request      |
| 401         | Unauthorized               | Missing or expired/blacklisted token    |
| 403         | Forbidden                  | Insufficient permissions                |
| 404         | Not Found                  | Resource does not exist                 |
| 409         | Conflict                   | Duplicate resource (e.g., email taken)  |
| 422         | Unprocessable Entity       | Validation errors                       |
| 429         | Too Many Requests          | Rate limit exceeded                     |
| 500         | Internal Server Error      | Unexpected server error                 |

---

## Rate Limiting

The API uses native .NET fixed-window rate limiting (partitioned by client IP).

| Policy   | Scope            | Limit          | Window   | Queue Limit |
| -------- | ---------------- | -------------- | -------- | ----------- |
| `fixed`  | General API      | 100 req        | 1 minute | 10          |
| `auth`   | Auth endpoints   | 10 req         | 1 minute | 0           |
| Global   | All (per IP)     | 200 req        | 1 minute | —           |

When rate-limited, the API returns `429 Too Many Requests` with a `Retry-After` header.

---

## API Endpoints

---

### 1. Auth

**Base path:** `/api/v1/auth`

---

#### POST `/api/v1/auth/login`

Authenticate with email and password.

- **Auth Required:** No

**Request Body:**

```json
{
  "email": "user@example.com",
  "password": "YourPassword123!"
}
```

**Success Response (200):**

```json
{
  "success": true,
  "data": {
    "accessToken": "eyJhbGciOiJIUzI1NiIs...",
    "refreshToken": "d4f8a2b1-xxxx-xxxx-xxxx-xxxxxxxxxxxx",
    "accessTokenExpires": "2026-04-10T12:15:00Z",
    "user": {
      "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "email": "user@example.com",
      "firstName": "John",
      "lastName": "Doe",
      "roles": ["TenantAdmin"],
      "permissions": ["users.read", "users.write", "roles.manage"]
    }
  },
  "timestamp": "2026-04-10T12:00:00Z"
}
```

**Error Responses:**

| Status | Message                       |
| ------ | ----------------------------- |
| 401    | Invalid email or password     |
| 422    | Validation errors             |

---

#### POST `/api/v1/auth/register`

Register a new user account.

- **Auth Required:** No

**Request Body:**

```json
{
  "email": "newuser@example.com",
  "password": "SecurePass123!",
  "firstName": "Jane",
  "lastName": "Smith"
}
```

**Success Response (200):**

```json
{
  "success": true,
  "data": {
    "accessToken": "eyJhbGciOiJIUzI1NiIs...",
    "refreshToken": "a1b2c3d4-xxxx-xxxx-xxxx-xxxxxxxxxxxx",
    "accessTokenExpires": "2026-04-10T12:15:00Z",
    "user": {
      "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "email": "newuser@example.com",
      "firstName": "Jane",
      "lastName": "Smith",
      "roles": ["User"],
      "permissions": []
    }
  },
  "timestamp": "2026-04-10T12:00:00Z"
}
```

**Error Responses:**

| Status | Message                                              |
| ------ | ---------------------------------------------------- |
| 409    | Email already registered                             |
| 422    | Validation errors (weak password, invalid email)     |

---

#### POST `/api/v1/auth/refresh-token`

Refresh an expired access token using a valid refresh token.

- **Auth Required:** No

**Request Body:**

```json
{
  "refreshToken": "d4f8a2b1-xxxx-xxxx-xxxx-xxxxxxxxxxxx"
}
```

**Success Response (200):**

```json
{
  "success": true,
  "data": {
    "accessToken": "eyJhbGciOiJIUzI1NiIs...(new)",
    "refreshToken": "e5g9b3c2-xxxx-xxxx-xxxx-xxxxxxxxxxxx(new)",
    "accessTokenExpires": "2026-04-10T12:30:00Z",
    "user": {
      "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "email": "user@example.com",
      "firstName": "John",
      "lastName": "Doe",
      "roles": ["TenantAdmin"],
      "permissions": ["users.read", "users.write"]
    }
  },
  "timestamp": "2026-04-10T12:15:00Z"
}
```

**Error Responses:**

| Status | Message                          |
| ------ | -------------------------------- |
| 401    | Invalid or expired refresh token |

---

#### POST `/api/v1/auth/revoke-token`

Revoke a refresh token (logout).

- **Auth Required:** Yes (Bearer Token)

**Request Body:**

```json
{
  "refreshToken": "d4f8a2b1-xxxx-xxxx-xxxx-xxxxxxxxxxxx"
}
```

**Success Response (200):**

```json
{
  "success": true
}
```

**Error Responses:**

| Status | Message      |
| ------ | ------------ |
| 401    | Unauthorized |

---

#### POST `/api/v1/auth/revoke-access-token`

Blacklist a JWT access token, preventing further use before its natural expiry. The token `jti` claim is stored in the cache until the token expires.

- **Auth Required:** Yes (Bearer Token)

**Request Body:**

```json
{
  "accessToken": "eyJhbGciOiJIUzI1NiIs..."
}
```

**Success Response (200):**

```json
{
  "success": true
}
```

**Error Responses:**

| Status | Message        |
| ------ | -------------- |
| 401    | Unauthorized   |
| 400    | Invalid token  |

---

#### POST `/api/v1/auth/forgot-password`

Request a password reset email. Always returns success (does not reveal whether the email exists).

- **Auth Required:** No

**Request Body:**

```json
{
  "email": "user@example.com"
}
```

**Success Response (200):**

```json
{
  "success": true
}
```

---

#### POST `/api/v1/auth/reset-password`

Reset password using a token received via email.

- **Auth Required:** No

**Request Body:**

```json
{
  "token": "base64-encoded-reset-token",
  "newPassword": "NewSecurePass123!",
  "confirmPassword": "NewSecurePass123!"
}
```

**Success Response (200):**

```json
{
  "success": true
}
```

**Error Responses:**

| Status | Message                      |
| ------ | ---------------------------- |
| 400    | Invalid or expired token     |
| 422    | Validation errors            |

---

#### POST `/api/v1/auth/change-password`

Change password for the authenticated user.

- **Auth Required:** Yes (Bearer Token)

**Request Body:**

```json
{
  "currentPassword": "OldPassword123!",
  "newPassword": "NewPassword456!",
  "confirmPassword": "NewPassword456!"
}
```

**Success Response (200):**

```json
{
  "success": true
}
```

**Error Responses:**

| Status | Message                  |
| ------ | ----------------------- |
| 400    | Current password incorrect |
| 401    | Unauthorized             |
| 422    | Validation errors        |

---

#### POST `/api/v1/auth/send-verification-email`

Send an email verification link to the authenticated user's email address.

- **Auth Required:** Yes (Bearer Token)

**Success Response (200):**

```json
{
  "success": true
}
```

**Error Responses:**

| Status | Message      |
| ------ | ------------ |
| 401    | Unauthorized |

---

#### GET `/api/v1/auth/verify-email?token={token}`

Verify a user's email address using the token from the verification email.

- **Auth Required:** No

**Query Parameters:**

| Parameter | Type   | Description               |
| --------- | ------ | ------------------------- |
| `token`   | string | Email verification token  |

**Success Response (200):**

```json
{
  "success": true
}
```

**Error Responses:**

| Status | Message                    |
| ------ | -------------------------- |
| 400    | Invalid or expired token   |

---

### 2. Tenants

**Base path:** `/api/v1/tenants`

---

#### POST `/api/v1/tenants/register`

Register a new tenant (organization). This creates a new isolated tenant with its own database.

- **Auth Required:** No

**Request Body:**

```json
{
  "name": "Acme Corp",
  "subdomain": "acme",
  "adminEmail": "admin@acme.com",
  "planId": "3fa85f64-5717-4562-b3fc-2c963f66afa6"
}
```

**Success Response (201):**

```json
{
  "success": true,
  "data": {
    "id": "7fa85f64-5717-4562-b3fc-2c963f66afa6",
    "name": "Acme Corp",
    "subdomain": "acme",
    "adminEmail": "admin@acme.com",
    "status": "Active",
    "logoUrl": null,
    "customDomain": null,
    "createdAt": "2026-04-10T12:00:00Z"
  },
  "timestamp": "2026-04-10T12:00:00Z"
}
```

**Error Responses:**

| Status | Message                                |
| ------ | -------------------------------------- |
| 409    | Subdomain already taken                |
| 422    | Validation errors                      |
| 404    | Plan not found                         |

---

#### GET `/api/v1/tenants/{id}`

Get tenant details by ID.

- **Auth Required:** Yes (Bearer Token)

**Path Parameters:**

| Parameter | Type | Description |
| --------- | ---- | ----------- |
| `id`      | GUID | Tenant ID   |

**Success Response (200):**

```json
{
  "success": true,
  "data": {
    "id": "7fa85f64-5717-4562-b3fc-2c963f66afa6",
    "name": "Acme Corp",
    "subdomain": "acme",
    "adminEmail": "admin@acme.com",
    "status": "Active",
    "logoUrl": "https://cdn.example.com/logos/acme.png",
    "customDomain": null,
    "createdAt": "2026-04-10T12:00:00Z",
    "timezone": "UTC",
    "locale": "en-US",
    "currentSubscription": {
      "id": "9fa85f64-5717-4562-b3fc-2c963f66afa6",
      "planName": "Professional",
      "status": "Active",
      "billingCycle": "Monthly",
      "price": 49.99,
      "endDate": "2026-05-10T12:00:00Z"
    }
  },
  "timestamp": "2026-04-10T12:00:00Z"
}
```

**Error Responses:**

| Status | Message          |
| ------ | ---------------- |
| 401    | Unauthorized     |
| 404    | Tenant not found |

---

#### GET `/api/v1/tenants/resolve?subdomain={subdomain}`

Resolve a tenant by subdomain (public endpoint for frontend initialization).

- **Auth Required:** No

**Query Parameters:**

| Parameter   | Type   | Description        |
| ----------- | ------ | ------------------ |
| `subdomain` | string | Tenant subdomain   |

**Success Response (200):**

```json
{
  "success": true,
  "data": {
    "id": "7fa85f64-5717-4562-b3fc-2c963f66afa6",
    "name": "Acme Corp",
    "subdomain": "acme",
    "status": "Active"
  },
  "timestamp": "2026-04-10T12:00:00Z"
}
```

**Error Responses:**

| Status | Message          |
| ------ | ---------------- |
| 404    | Tenant not found |

---

### 3. Users

**Base path:** `/api/v1/users`

All endpoints require **Bearer Token** authentication.

---

#### GET `/api/v1/users`

Get a paginated list of users within the current tenant.

**Query Parameters:**

| Parameter    | Type    | Default | Description              |
| ------------ | ------- | ------- | ------------------------ |
| `pageNumber` | int     | 1       | Page number (1-based)    |
| `pageSize`   | int     | 10      | Items per page (max 100) |
| `search`     | string? | null    | Search by name or email  |

**Example:** `GET /api/v1/users?pageNumber=1&pageSize=20&search=john`

**Success Response (200):**

```json
{
  "success": true,
  "data": {
    "items": [
      {
        "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
        "email": "john@acme.com",
        "firstName": "John",
        "lastName": "Doe",
        "isActive": true,
        "lastLoginAt": "2026-04-09T18:30:00Z",
        "createdAt": "2026-01-15T10:00:00Z",
        "roles": ["TenantAdmin"]
      }
    ],
    "totalCount": 42,
    "pageNumber": 1,
    "pageSize": 20,
    "totalPages": 3,
    "hasPrevious": false,
    "hasNext": true
  },
  "timestamp": "2026-04-10T12:00:00Z"
}
```

**Error Responses:**

| Status | Message      |
| ------ | ------------ |
| 401    | Unauthorized |

---

#### GET `/api/v1/users/{userId}`

Get a specific user by ID.

**Path Parameters:**

| Parameter | Type | Description |
| --------- | ---- | ----------- |
| `userId`  | GUID | User ID     |

**Success Response (200):**

```json
{
  "success": true,
  "data": {
    "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
    "email": "john@acme.com",
    "firstName": "John",
    "lastName": "Doe",
    "isActive": true,
    "lastLoginAt": "2026-04-09T18:30:00Z",
    "createdAt": "2026-01-15T10:00:00Z",
    "roles": ["TenantAdmin"]
  },
  "timestamp": "2026-04-10T12:00:00Z"
}
```

**Error Responses:**

| Status | Message        |
| ------ | -------------- |
| 401    | Unauthorized   |
| 404    | User not found |

---

#### POST `/api/v1/users`

Create a new user within the current tenant.

**Request Body:**

```json
{
  "email": "newuser@acme.com",
  "password": "SecurePass123!",
  "firstName": "Jane",
  "lastName": "Smith",
  "phoneNumber": "+1234567890",
  "roleIds": [
    "1fa85f64-5717-4562-b3fc-2c963f66afa6"
  ]
}
```

**Success Response (201):**

```json
{
  "success": true,
  "data": {
    "id": "5fa85f64-5717-4562-b3fc-2c963f66afa6",
    "email": "newuser@acme.com",
    "firstName": "Jane",
    "lastName": "Smith",
    "isActive": true,
    "lastLoginAt": null,
    "createdAt": "2026-04-10T12:00:00Z",
    "roles": ["User"]
  },
  "timestamp": "2026-04-10T12:00:00Z"
}
```

**Error Responses:**

| Status | Message                   |
| ------ | ------------------------- |
| 401    | Unauthorized              |
| 409    | Email already registered  |
| 422    | Validation errors         |

---

#### PUT `/api/v1/users/{userId}`

Update an existing user.

**Path Parameters:**

| Parameter | Type | Description |
| --------- | ---- | ----------- |
| `userId`  | GUID | User ID     |

**Request Body:**

```json
{
  "firstName": "Jane",
  "lastName": "Doe",
  "phoneNumber": "+1234567890",
  "isActive": true,
  "avatarUrl": "https://cdn.example.com/avatars/jane.png"
}
```

**Success Response (200):**

```json
{
  "success": true
}
```

**Error Responses:**

| Status | Message        |
| ------ | -------------- |
| 401    | Unauthorized   |
| 404    | User not found |
| 422    | Validation errors |

---

#### DELETE `/api/v1/users/{userId}`

Soft-delete a user.

**Path Parameters:**

| Parameter | Type | Description |
| --------- | ---- | ----------- |
| `userId`  | GUID | User ID     |

**Success Response (200):**

```json
{
  "success": true
}
```

**Error Responses:**

| Status | Message        |
| ------ | -------------- |
| 401    | Unauthorized   |
| 404    | User not found |

---

#### DELETE `/api/v1/users/bulk`

Bulk soft-delete multiple users.

**Request Body:**

```json
{
  "userIds": [
    "3fa85f64-5717-4562-b3fc-2c963f66afa6",
    "4fa85f64-5717-4562-b3fc-2c963f66afa6"
  ]
}
```

**Success Response (200):**

```json
{
  "success": true
}
```

**Error Responses:**

| Status | Message      |
| ------ | ------------ |
| 401    | Unauthorized |
| 422    | Validation errors |

---

#### PUT `/api/v1/users/{userId}/roles`

Replace all roles for a user (set roles).

**Path Parameters:**

| Parameter | Type | Description |
| --------- | ---- | ----------- |
| `userId`  | GUID | User ID     |

**Request Body:**

```json
{
  "roleIds": [
    "1fa85f64-5717-4562-b3fc-2c963f66afa6",
    "2fa85f64-5717-4562-b3fc-2c963f66afa6"
  ]
}
```

**Success Response (200):**

```json
{
  "success": true
}
```

**Error Responses:**

| Status | Message              |
| ------ | -------------------- |
| 401    | Unauthorized         |
| 404    | User not found       |

---

#### POST `/api/v1/users/{userId}/roles/{roleId}`

Assign a single role to a user.

**Path Parameters:**

| Parameter | Type | Description      |
| --------- | ---- | ---------------- |
| `userId`  | GUID | Target user ID   |
| `roleId`  | GUID | Role ID to assign |

**Success Response (200):**

```json
{
  "success": true
}
```

**Error Responses:**

| Status | Message                    |
| ------ | -------------------------- |
| 401    | Unauthorized               |
| 404    | User or Role not found     |

---

#### DELETE `/api/v1/users/{userId}/roles/{roleId}`

Remove a role from a user.

**Path Parameters:**

| Parameter | Type | Description        |
| --------- | ---- | ------------------ |
| `userId`  | GUID | Target user ID     |
| `roleId`  | GUID | Role ID to remove  |

**Success Response (200):**

```json
{
  "success": true
}
```

**Error Responses:**

| Status | Message                    |
| ------ | -------------------------- |
| 401    | Unauthorized               |
| 404    | User or Role not found     |

---

#### PATCH `/api/v1/users/{userId}/lock`

Lock or unlock a user account.

**Path Parameters:**

| Parameter | Type | Description |
| --------- | ---- | ----------- |
| `userId`  | GUID | User ID     |

**Request Body:**

```json
{
  "locked": true,
  "reason": "Suspicious activity detected"
}
```

**Success Response (200):**

```json
{
  "success": true
}
```

**Error Responses:**

| Status | Message        |
| ------ | -------------- |
| 401    | Unauthorized   |
| 404    | User not found |

---

### 4. Roles

**Base path:** `/api/v1/roles`

All endpoints require **Bearer Token** authentication.

---

#### GET `/api/v1/roles`

Get all roles with their associated permissions.

**Success Response (200):**

```json
{
  "success": true,
  "data": [
    {
      "id": "1fa85f64-5717-4562-b3fc-2c963f66afa6",
      "name": "TenantAdmin",
      "description": "Full access to tenant management",
      "isSystemRole": true,
      "permissions": ["users.read", "users.write", "roles.manage", "settings.manage"]
    },
    {
      "id": "2fa85f64-5717-4562-b3fc-2c963f66afa6",
      "name": "User",
      "description": "Basic user access",
      "isSystemRole": true,
      "permissions": ["users.read"]
    }
  ],
  "timestamp": "2026-04-10T12:00:00Z"
}
```

**Error Responses:**

| Status | Message      |
| ------ | ------------ |
| 401    | Unauthorized |

---

#### GET `/api/v1/roles/{roleId}`

Get a specific role by ID with its permissions.

**Path Parameters:**

| Parameter | Type | Description |
| --------- | ---- | ----------- |
| `roleId`  | GUID | Role ID     |

**Success Response (200):**

```json
{
  "success": true,
  "data": {
    "id": "1fa85f64-5717-4562-b3fc-2c963f66afa6",
    "name": "TenantAdmin",
    "description": "Full access to tenant management",
    "isSystemRole": true,
    "permissions": ["users.read", "users.write", "roles.manage"]
  },
  "timestamp": "2026-04-10T12:00:00Z"
}
```

**Error Responses:**

| Status | Message        |
| ------ | -------------- |
| 401    | Unauthorized   |
| 404    | Role not found |

---

#### POST `/api/v1/roles`

Create a new role with assigned permissions.

**Request Body:**

```json
{
  "name": "Editor",
  "description": "Can edit content",
  "permissionIds": [
    "5fa85f64-5717-4562-b3fc-2c963f66afa6",
    "6fa85f64-5717-4562-b3fc-2c963f66afa6"
  ]
}
```

**Success Response (201):**

```json
{
  "success": true,
  "data": {
    "id": "8fa85f64-5717-4562-b3fc-2c963f66afa6",
    "name": "Editor",
    "description": "Can edit content",
    "isSystemRole": false,
    "permissions": ["content.read", "content.write"]
  },
  "timestamp": "2026-04-10T12:00:00Z"
}
```

**Error Responses:**

| Status | Message                    |
| ------ | -------------------------- |
| 401    | Unauthorized               |
| 409    | Role name already exists   |
| 422    | Validation errors          |

---

#### PUT `/api/v1/roles/{roleId}`

Update an existing role and its permissions.

**Path Parameters:**

| Parameter | Type | Description |
| --------- | ---- | ----------- |
| `roleId`  | GUID | Role ID     |

**Request Body:**

```json
{
  "name": "Editor",
  "description": "Updated description",
  "permissionIds": [
    "5fa85f64-5717-4562-b3fc-2c963f66afa6",
    "6fa85f64-5717-4562-b3fc-2c963f66afa6",
    "7fa85f64-5717-4562-b3fc-2c963f66afa6"
  ]
}
```

**Success Response (200):**

```json
{
  "success": true
}
```

**Error Responses:**

| Status | Message                    |
| ------ | -------------------------- |
| 401    | Unauthorized               |
| 404    | Role not found             |
| 409    | Role name already exists   |
| 422    | Validation errors          |

---

#### DELETE `/api/v1/roles/{roleId}`

Delete a role. System roles cannot be deleted.

**Path Parameters:**

| Parameter | Type | Description |
| --------- | ---- | ----------- |
| `roleId`  | GUID | Role ID     |

**Success Response (200):**

```json
{
  "success": true
}
```

**Error Responses:**

| Status | Message                         |
| ------ | ------------------------------- |
| 401    | Unauthorized                    |
| 400    | Cannot delete system role       |
| 404    | Role not found                  |

---

### 5. Permissions

**Base path:** `/api/v1/permissions`

---

#### GET `/api/v1/permissions`

Get all available permissions.

- **Auth Required:** Yes (Bearer Token)

**Success Response (200):**

```json
{
  "success": true,
  "data": [
    {
      "id": "5fa85f64-5717-4562-b3fc-2c963f66afa6",
      "key": "users.read",
      "name": "Read Users",
      "description": "View user list and details",
      "level": "Tenant",
      "group": "Users"
    },
    {
      "id": "6fa85f64-5717-4562-b3fc-2c963f66afa6",
      "key": "users.write",
      "name": "Write Users",
      "description": "Create and modify users",
      "level": "Tenant",
      "group": "Users"
    }
  ],
  "timestamp": "2026-04-10T12:00:00Z"
}
```

**Error Responses:**

| Status | Message      |
| ------ | ------------ |
| 401    | Unauthorized |

---

### 6. Subscriptions

**Base path:** `/api/v1/subscriptions`

---

#### GET `/api/v1/subscriptions/plans`

Get all available subscription plans.

- **Auth Required:** No

**Success Response (200):**

```json
{
  "success": true,
  "data": [
    {
      "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "name": "Starter",
      "description": "Perfect for small teams",
      "tier": "Basic",
      "monthlyPrice": 19.99,
      "yearlyPrice": 199.99,
      "maxUsers": 5,
      "maxStorageBytes": 1073741824,
      "maxApiCallsPerMonth": 10000,
      "trialDays": 14,
      "features": {
        "customBranding": false,
        "apiAccess": true,
        "prioritySupport": false,
        "ssoIntegration": false
      }
    }
  ],
  "timestamp": "2026-04-10T12:00:00Z"
}
```

---

#### GET `/api/v1/subscriptions/tenant/{tenantId}`

Get subscriptions for a specific tenant.

- **Auth Required:** Yes (Bearer Token)

**Path Parameters:**

| Parameter  | Type | Description |
| ---------- | ---- | ----------- |
| `tenantId` | GUID | Tenant ID   |

**Success Response (200):**

```json
{
  "success": true,
  "data": [
    {
      "id": "9fa85f64-5717-4562-b3fc-2c963f66afa6",
      "tenantId": "7fa85f64-5717-4562-b3fc-2c963f66afa6",
      "planName": "Professional",
      "status": "Active",
      "billingCycle": "Monthly",
      "currentPrice": 49.99,
      "currency": "USD",
      "startDate": "2026-03-10T00:00:00Z",
      "endDate": "2026-04-10T00:00:00Z",
      "trialEndDate": null
    }
  ],
  "timestamp": "2026-04-10T12:00:00Z"
}
```

**Error Responses:**

| Status | Message          |
| ------ | ---------------- |
| 401    | Unauthorized     |
| 404    | Tenant not found |

---

#### POST `/api/v1/subscriptions/webhook`

Handle Stripe payment webhook events. This endpoint is called by Stripe, not by the frontend.

- **Auth Required:** No
- **Headers:** `Stripe-Signature` (provided by Stripe)
- **Body:** Raw Stripe event payload

> **Note:** This endpoint is for Stripe server-to-server communication only. Do not call this from the frontend.

---

### 7. Notifications

**Base path:** `/api/v1/notifications`

All endpoints require **Bearer Token** authentication. Notifications are scoped to the current user.

---

#### GET `/api/v1/notifications`

Get paginated notifications for the authenticated user.

**Query Parameters:**

| Parameter    | Type    | Default | Description                      |
| ------------ | ------- | ------- | -------------------------------- |
| `pageNumber` | int     | 1       | Page number (1-based)            |
| `pageSize`   | int     | 10      | Items per page (max 100)         |
| `isRead`     | bool?   | null    | Filter by read status            |
| `type`       | string? | null    | Filter by notification type      |

**Example:** `GET /api/v1/notifications?pageNumber=1&pageSize=20&isRead=false`

**Success Response (200):**

```json
{
  "success": true,
  "data": {
    "items": [
      {
        "id": "a1b2c3d4-5717-4562-b3fc-2c963f66afa6",
        "title": "Welcome!",
        "message": "Your account has been set up.",
        "type": "info",
        "isRead": false,
        "actionUrl": "/dashboard",
        "readAt": null,
        "createdAt": "2026-04-10T12:00:00Z"
      }
    ],
    "totalCount": 5,
    "pageNumber": 1,
    "pageSize": 20,
    "totalPages": 1,
    "hasPrevious": false,
    "hasNext": false
  },
  "timestamp": "2026-04-10T12:00:00Z"
}
```

**Error Responses:**

| Status | Message      |
| ------ | ------------ |
| 401    | Unauthorized |

---

#### PATCH `/api/v1/notifications/{notificationId}/read`

Mark a single notification as read.

**Path Parameters:**

| Parameter        | Type | Description     |
| ---------------- | ---- | --------------- |
| `notificationId` | GUID | Notification ID |

**Success Response (200):**

```json
{
  "success": true
}
```

**Error Responses:**

| Status | Message                |
| ------ | ---------------------- |
| 401    | Unauthorized           |
| 404    | Notification not found |

---

#### PATCH `/api/v1/notifications/read-all`

Mark all notifications as read for the authenticated user.

**Success Response (200):**

```json
{
  "success": true
}
```

**Error Responses:**

| Status | Message      |
| ------ | ------------ |
| 401    | Unauthorized |

---

#### DELETE `/api/v1/notifications/{notificationId}`

Delete a single notification.

**Path Parameters:**

| Parameter        | Type | Description     |
| ---------------- | ---- | --------------- |
| `notificationId` | GUID | Notification ID |

**Success Response (200):**

```json
{
  "success": true
}
```

**Error Responses:**

| Status | Message                |
| ------ | ---------------------- |
| 401    | Unauthorized           |
| 404    | Notification not found |

---

#### DELETE `/api/v1/notifications/all-read`

Delete all read notifications for the authenticated user.

**Success Response (200):**

```json
{
  "success": true
}
```

**Error Responses:**

| Status | Message      |
| ------ | ------------ |
| 401    | Unauthorized |

---

### 8. Audit

**Base path:** `/api/v1/audit`

---

#### GET `/api/v1/audit`

Get paginated audit logs for the current tenant.

- **Auth Required:** Yes (Bearer Token)

**Query Parameters:**

| Parameter    | Type    | Default | Description              |
| ------------ | ------- | ------- | ------------------------ |
| `pageNumber` | int     | 1       | Page number (1-based)    |
| `pageSize`   | int     | 10      | Items per page (max 100) |

**Success Response (200):**

```json
{
  "success": true,
  "data": {
    "items": [
      {
        "id": "b2c3d4e5-5717-4562-b3fc-2c963f66afa6",
        "entityName": "User",
        "entityId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
        "action": "Modified",
        "changes": "{\"FirstName\":{\"Old\":\"John\",\"New\":\"Jonathan\"}}",
        "performedBy": "admin@acme.com",
        "performedAt": "2026-04-10T12:00:00Z",
        "ipAddress": "192.168.1.1"
      }
    ],
    "totalCount": 150,
    "pageNumber": 1,
    "pageSize": 10,
    "totalPages": 15,
    "hasPrevious": false,
    "hasNext": true
  },
  "timestamp": "2026-04-10T12:00:00Z"
}
```

**Error Responses:**

| Status | Message      |
| ------ | ------------ |
| 401    | Unauthorized |

---

## SignalR (Real-Time Notifications)

**Hub URL:** `wss://localhost:7001/hubs/notifications`

### Connection

Connect using the `@microsoft/signalr` npm package with JWT authentication:

```typescript
import * as signalR from "@microsoft/signalr";

const connection = new signalR.HubConnectionBuilder()
  .withUrl("https://localhost:7001/hubs/notifications", {
    accessTokenFactory: () => getAccessToken(),
  })
  .withAutomaticReconnect()
  .build();

await connection.start();
```

### Auto-Grouping

Upon connection, users are automatically added to groups based on JWT claims:

- `tenant:{tenantId}` — receives tenant-wide notifications
- `user:{userId}` — receives user-specific notifications

### Connection Limits

| Setting | Value |
|---------|-------|
| Max message size | 32 KB |
| Keep-alive interval | 15 seconds |
| Client timeout | 30 seconds |
| Backplane | Optional Redis (via `SignalR:UseRedisBackplane` setting) |

### Server-to-Client Events

Listen for these events on the client:

#### `ReceiveNotification`

General-purpose notification.

```typescript
connection.on("ReceiveNotification", (message: NotificationMessage) => {
  console.log(message);
});

// NotificationMessage
{
  "title": "Welcome!",
  "body": "Your account has been set up.",
  "type": "info",          // "info" | "success" | "warning" | "error"
  "timestamp": "2026-04-10T12:00:00Z"
}
```

#### `SubscriptionUpdated`

Fired when a tenant's subscription changes.

```typescript
connection.on("SubscriptionUpdated", (message: SubscriptionUpdateMessage) => {
  console.log(message);
});

// SubscriptionUpdateMessage
{
  "planName": "Professional",
  "status": "Active",
  "effectiveDate": "2026-04-10T00:00:00Z"
}
```

#### `SystemAlert`

System-wide alert message.

```typescript
connection.on("SystemAlert", (message: AlertMessage) => {
  console.log(message);
});

// AlertMessage
{
  "level": "warning",       // "info" | "warning" | "error"
  "message": "Scheduled maintenance at 2 AM UTC.",
  "timestamp": "2026-04-10T12:00:00Z"
}
```

---

## Health Check

#### GET `/health`

Check if the API and its dependencies are healthy.

- **Auth Required:** No

**Success Response (200):**

```json
{
  "status": "Healthy",
  "entries": {
    "master-db": { "status": "Healthy" },
    "redis": { "status": "Healthy" }
  }
}
```

---

## TypeScript Interfaces

Copy these interfaces into your frontend project for type-safe API integration:

```typescript
// ─── Generic API Response ────────────────────────────────────────────

interface ApiResponse<T> {
  success: boolean;
  data: T | null;
  message: string | null;
  errors: string[] | null;
  timestamp: string; // ISO 8601
}

// ─── Auth ────────────────────────────────────────────────────────────

interface LoginRequest {
  email: string;
  password: string;
}

interface RegisterRequest {
  email: string;
  password: string;
  firstName: string;
  lastName: string;
}

interface RefreshTokenRequest {
  refreshToken: string;
}

interface RevokeTokenRequest {
  refreshToken: string;
}

interface RevokeAccessTokenRequest {
  accessToken: string;
}

interface ForgotPasswordRequest {
  email: string;
}

interface ResetPasswordRequest {
  token: string;
  newPassword: string;
  confirmPassword: string;
}

interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
  confirmPassword: string;
}

interface AuthTokensDto {
  accessToken: string;
  refreshToken: string;
  accessTokenExpires: string; // ISO 8601
  user: UserInfoDto;
}

interface UserInfoDto {
  id: string; // GUID
  email: string;
  firstName: string;
  lastName: string;
  roles: string[];
  permissions: string[];
}

// ─── Tenants ─────────────────────────────────────────────────────────

interface CreateTenantRequest {
  name: string;
  subdomain: string;
  adminEmail: string;
  planId: string; // GUID
}

interface TenantDto {
  id: string;
  name: string;
  subdomain: string;
  adminEmail: string;
  status: string;
  logoUrl: string | null;
  customDomain: string | null;
  createdAt: string;
}

interface TenantDetailDto extends TenantDto {
  timezone: string;
  locale: string;
  currentSubscription: SubscriptionSummaryDto | null;
}

interface SubscriptionSummaryDto {
  id: string;
  planName: string;
  status: string;
  billingCycle: string;
  price: number;
  endDate: string | null;
}

// ─── Users ───────────────────────────────────────────────────────────

interface CreateUserRequest {
  email: string;
  password: string;
  firstName: string;
  lastName: string;
  phoneNumber?: string;
  roleIds?: string[];
}

interface UpdateUserRequest {
  firstName: string;
  lastName: string;
  phoneNumber?: string;
  isActive: boolean;
  avatarUrl?: string;
}

interface BulkDeleteUsersRequest {
  userIds: string[];
}

interface AssignRolesRequest {
  roleIds: string[];
}

interface LockUserRequest {
  locked: boolean;
  reason?: string;
}

interface UserDto {
  id: string;
  email: string;
  firstName: string;
  lastName: string;
  isActive: boolean;
  lastLoginAt: string | null;
  createdAt: string;
  roles: string[];
}

interface PagedResult<T> {
  items: T[];
  totalCount: number;
  pageNumber: number;
  pageSize: number;
  totalPages: number;
  hasPrevious: boolean;
  hasNext: boolean;
}

// ─── Roles ───────────────────────────────────────────────────────────

interface CreateRoleRequest {
  name: string;
  description: string | null;
  permissionIds: string[]; // GUIDs
}

interface UpdateRoleRequest {
  name: string;
  description: string | null;
  permissionIds: string[];
}

interface RoleDto {
  id: string;
  name: string;
  description: string | null;
  isSystemRole: boolean;
  permissions: string[]; // permission keys
}

// ─── Permissions ─────────────────────────────────────────────────────

interface PermissionDto {
  id: string;
  key: string;
  name: string;
  description: string | null;
  level: string;
  group: string | null;
}

// ─── Subscriptions ───────────────────────────────────────────────────

interface PlanDto {
  id: string;
  name: string;
  description: string;
  tier: string;
  monthlyPrice: number;
  yearlyPrice: number;
  maxUsers: number;
  maxStorageBytes: number;
  maxApiCallsPerMonth: number;
  trialDays: number;
  features: Record<string, boolean>;
}

interface SubscriptionDto {
  id: string;
  tenantId: string;
  planName: string;
  status: string;
  billingCycle: string;
  currentPrice: number;
  currency: string;
  startDate: string;
  endDate: string | null;
  trialEndDate: string | null;
}

// ─── Notifications ───────────────────────────────────────────────────

interface NotificationDto {
  id: string;
  title: string;
  message: string;
  type: "info" | "success" | "warning" | "error";
  isRead: boolean;
  actionUrl: string | null;
  readAt: string | null;
  createdAt: string;
}

// ─── Audit ───────────────────────────────────────────────────────────

interface AuditLogDto {
  id: string;
  entityName: string;
  entityId: string;
  action: string;
  changes: string; // JSON string
  performedBy: string;
  performedAt: string;
  ipAddress: string | null;
}

// ─── SignalR Messages ────────────────────────────────────────────────

interface NotificationMessage {
  title: string;
  body: string;
  type: "info" | "success" | "warning" | "error";
  timestamp: string;
}

interface SubscriptionUpdateMessage {
  planName: string;
  status: string;
  effectiveDate: string;
}

interface AlertMessage {
  level: "info" | "warning" | "error";
  message: string;
  timestamp: string;
}
```

---

## Quick Reference — All Endpoints

| Method | Endpoint                                          | Auth  | Description                           |
| ------ | ------------------------------------------------- | ----- | ------------------------------------- |
| POST   | `/api/v1/auth/login`                              | No    | Login with email/password             |
| POST   | `/api/v1/auth/register`                           | No    | Register new user                     |
| POST   | `/api/v1/auth/refresh-token`                      | No    | Refresh access token                  |
| POST   | `/api/v1/auth/revoke-token`                       | Yes   | Revoke refresh token (logout)         |
| POST   | `/api/v1/auth/revoke-access-token`                | Yes   | Blacklist a JWT access token          |
| POST   | `/api/v1/auth/forgot-password`                    | No    | Request password reset email          |
| POST   | `/api/v1/auth/reset-password`                     | No    | Reset password with token             |
| POST   | `/api/v1/auth/change-password`                    | Yes   | Change password (authenticated)       |
| POST   | `/api/v1/auth/send-verification-email`            | Yes   | Send email verification link          |
| GET    | `/api/v1/auth/verify-email?token=`                | No    | Verify email address                  |
| GET    | `/api/v1/tenants/resolve?subdomain=`              | No    | Resolve tenant by subdomain           |
| POST   | `/api/v1/tenants/register`                        | No    | Register new tenant                   |
| GET    | `/api/v1/tenants/{id}`                            | Yes   | Get tenant details                    |
| GET    | `/api/v1/users`                                   | Yes   | List users (paginated)                |
| GET    | `/api/v1/users/{userId}`                          | Yes   | Get user by ID                        |
| POST   | `/api/v1/users`                                   | Yes   | Create a new user                     |
| PUT    | `/api/v1/users/{userId}`                          | Yes   | Update a user                         |
| DELETE | `/api/v1/users/{userId}`                          | Yes   | Delete a user                         |
| DELETE | `/api/v1/users/bulk`                              | Yes   | Bulk delete users                     |
| PUT    | `/api/v1/users/{userId}/roles`                    | Yes   | Set user roles                        |
| POST   | `/api/v1/users/{userId}/roles/{roleId}`           | Yes   | Assign role to user                   |
| DELETE | `/api/v1/users/{userId}/roles/{roleId}`           | Yes   | Remove role from user                 |
| PATCH  | `/api/v1/users/{userId}/lock`                     | Yes   | Lock/unlock user account              |
| GET    | `/api/v1/roles`                                   | Yes   | List all roles                        |
| GET    | `/api/v1/roles/{roleId}`                          | Yes   | Get role by ID                        |
| POST   | `/api/v1/roles`                                   | Yes   | Create a new role                     |
| PUT    | `/api/v1/roles/{roleId}`                          | Yes   | Update a role                         |
| DELETE | `/api/v1/roles/{roleId}`                          | Yes   | Delete a role                         |
| GET    | `/api/v1/permissions`                             | Yes   | List all permissions                  |
| GET    | `/api/v1/subscriptions/plans`                     | No    | List available plans                  |
| GET    | `/api/v1/subscriptions/tenant/{tenantId}`         | Yes   | Get tenant subscriptions              |
| POST   | `/api/v1/subscriptions/webhook`                   | No*   | Stripe webhook (server-to-server)     |
| GET    | `/api/v1/notifications`                           | Yes   | List notifications (paginated)        |
| PATCH  | `/api/v1/notifications/{id}/read`                 | Yes   | Mark notification as read             |
| PATCH  | `/api/v1/notifications/read-all`                  | Yes   | Mark all notifications as read        |
| DELETE | `/api/v1/notifications/{id}`                      | Yes   | Delete a notification                 |
| DELETE | `/api/v1/notifications/all-read`                  | Yes   | Delete all read notifications         |
| GET    | `/api/v1/audit`                                   | Yes   | Get audit logs (paginated)            |
| GET    | `/health`                                         | No    | Health check                          |
| WSS    | `/hubs/notifications`                             | Yes   | SignalR real-time notifications        |

> *Stripe webhook uses signature verification instead of JWT auth.
