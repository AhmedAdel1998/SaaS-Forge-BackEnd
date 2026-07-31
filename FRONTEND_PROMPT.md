Build login, registration, and auth pages for a multi-tenant SaaS app. Use the following API contracts exactly.

## Base URL

`https://localhost:7001/api/v1.0`

## Required Headers

| Header | When Required | Description |
|---|---|---|
| `Content-Type` | All requests with body | Always `application/json` |
| `X-Tenant-Subdomain` | All endpoints EXCEPT tenant registration and plans | The tenant subdomain (e.g. `acme`) |
| `Authorization` | Authenticated endpoints | `Bearer {accessToken}` |

## Response Wrapper

All API responses use this wrapper:

```json
// Success
{ "success": true, "data": { ... } }

// Error
{ "success": false, "error": "Main error message", "errors": ["detail1", "detail2"] }
```

---

## 1. Tenant Registration — `POST /tenants/register`

**Auth:** None required  
**Tenant Header:** Not required  
**Response Status:** `201 Created`

### Request Body

| Field | Type | Required | Validation |
|---|---|---|---|
| `name` | string | Yes | Not empty, max 200 chars |
| `subdomain` | string | Yes | Not empty, max 63 chars, regex: `^[a-z0-9]([a-z0-9-]*[a-z0-9])?$` — lowercase alphanumeric + hyphens, must start/end with alphanumeric |
| `adminEmail` | string | Yes | Not empty, valid email |
| `adminPassword` | string | Yes | Not empty, min 8 chars, must contain: 1 uppercase, 1 lowercase, 1 digit, 1 special character |
| `adminFirstName` | string | Yes | Not empty, max 100 chars |
| `adminLastName` | string | Yes | Not empty, max 100 chars |
| `planId` | GUID string | Yes | Not empty, must be one of the plan IDs below |

### Password Validation Messages

- `"Password must contain at least one uppercase letter."`
- `"Password must contain at least one lowercase letter."`
- `"Password must contain at least one digit."`
- `"Password must contain at least one special character."`

### Subdomain Validation Message

- `"Subdomain must be lowercase alphanumeric with optional hyphens."`

### Available Plans

| Plan | ID |
|---|---|
| Free | `11111111-1111-1111-1111-111111111111` |
| Starter | `22222222-2222-2222-2222-222222222222` |
| Professional | `33333333-3333-3333-3333-333333333333` |
| Enterprise | `44444444-4444-4444-4444-444444444444` |

### Example Request

```json
{
  "name": "Acme Corp",
  "subdomain": "acme",
  "adminEmail": "admin@acme.com",
  "adminPassword": "Admin@1234!",
  "adminFirstName": "Admin",
  "adminLastName": "User",
  "planId": "11111111-1111-1111-1111-111111111111"
}
```

### Success Response (201)

```json
{
  "success": true,
  "data": {
    "tenant": {
      "id": "guid",
      "name": "string",
      "subdomain": "string",
      "adminEmail": "string",
      "status": "Active",
      "logoUrl": null,
      "customDomain": null,
      "createdAt": "2026-04-14T12:00:00Z"
    },
    "auth": {
      "accessToken": "jwt-string",
      "refreshToken": "string",
      "accessTokenExpires": "2026-04-14T12:15:00Z",
      "user": {
        "id": "guid",
        "email": "string",
        "firstName": "string",
        "lastName": "string",
        "roles": ["TenantAdmin", "User"],
        "permissions": ["string"]
      }
    }
  }
}
```

On success, store `accessToken`, `refreshToken`, `subdomain`, and `user` in state/localStorage, then redirect to dashboard. The user is already authenticated — no separate login needed.

---

## 2. Login — `POST /auth/login`

**Auth:** None required  
**Tenant Header:** `X-Tenant-Subdomain: {subdomain}` — **REQUIRED**  
**Response Status:** `200 OK`

### Request Body

| Field | Type | Required | Validation |
|---|---|---|---|
| `email` | string | Yes | Not empty, valid email |
| `password` | string | Yes | Not empty, min 6 chars |

### Example Request

```
POST /api/v1.0/auth/login
Content-Type: application/json
X-Tenant-Subdomain: acme
```

```json
{
  "email": "admin@acme.com",
  "password": "Admin@1234!"
}
```

### Success Response (200)

```json
{
  "success": true,
  "data": {
    "accessToken": "jwt-string",
    "refreshToken": "string",
    "accessTokenExpires": "2026-04-14T12:15:00Z",
    "user": {
      "id": "guid",
      "email": "string",
      "firstName": "string",
      "lastName": "string",
      "roles": ["TenantAdmin", "User"],
      "permissions": ["string"]
    }
  }
}
```

---

## 3. User Registration (within existing tenant) — `POST /auth/register`

**Auth:** None required  
**Tenant Header:** `X-Tenant-Subdomain: {subdomain}` — **REQUIRED**  
**Response Status:** `200 OK`

### Request Body

| Field | Type | Required | Validation |
|---|---|---|---|
| `email` | string | Yes | Not empty, valid email |
| `password` | string | Yes | Not empty, min 8 chars, must contain: 1 uppercase, 1 lowercase, 1 digit, 1 special character |
| `firstName` | string | Yes | Not empty, max 100 chars |
| `lastName` | string | Yes | Not empty, max 100 chars |

### Example Request

```
POST /api/v1.0/auth/register
Content-Type: application/json
X-Tenant-Subdomain: acme
```

```json
{
  "email": "john@acme.com",
  "password": "User@1234!",
  "firstName": "John",
  "lastName": "Doe"
}
```

### Success Response (200)

```json
{
  "success": true,
  "data": {
    "accessToken": "jwt-string",
    "refreshToken": "string",
    "accessTokenExpires": "2026-04-14T12:15:00Z",
    "user": {
      "id": "guid",
      "email": "string",
      "firstName": "string",
      "lastName": "string",
      "roles": ["User"],
      "permissions": ["string"]
    }
  }
}
```

---

## 4. Refresh Token — `POST /auth/refresh-token`

**Auth:** None required  
**Tenant Header:** `X-Tenant-Subdomain: {subdomain}` — **REQUIRED**  
**Response Status:** `200 OK`

### Request Body

| Field | Type | Required |
|---|---|---|
| `refreshToken` | string | Yes |

### Example Request

```json
{
  "refreshToken": "existing-refresh-token-value"
}
```

---

## 5. Logout (Revoke Tokens) — `POST /auth/revoke-token`

**Auth:** `Authorization: Bearer {accessToken}` — **REQUIRED**  
**Tenant Header:** `X-Tenant-Subdomain: {subdomain}` — **REQUIRED**  
**Response Status:** `200 OK`

### Request Body

| Field | Type | Required |
|---|---|---|
| `refreshToken` | string | Yes |

---

## 6. Forgot Password — `POST /auth/forgot-password`

**Auth:** None required  
**Tenant Header:** `X-Tenant-Subdomain: {subdomain}` — **REQUIRED**  
**Response Status:** `200 OK`

### Request Body

| Field | Type | Required |
|---|---|---|
| `email` | string | Yes |

---

## 7. Reset Password — `POST /auth/reset-password`

**Auth:** None required  
**Tenant Header:** `X-Tenant-Subdomain: {subdomain}` — **REQUIRED**  
**Response Status:** `200 OK`

### Request Body

| Field | Type | Required |
|---|---|---|
| `token` | string | Yes |
| `newPassword` | string | Yes |
| `confirmPassword` | string | Yes |

---

## 8. Change Password — `POST /auth/change-password`

**Auth:** `Authorization: Bearer {accessToken}` — **REQUIRED**  
**Tenant Header:** `X-Tenant-Subdomain: {subdomain}` — **REQUIRED**  
**Response Status:** `200 OK`

### Request Body

| Field | Type | Required |
|---|---|---|
| `currentPassword` | string | Yes |
| `newPassword` | string | Yes |
| `confirmPassword` | string | Yes |

---

## 9. Verify Email — `GET /auth/verify-email?token={token}`

**Auth:** None required  
**Tenant Header:** `X-Tenant-Subdomain: {subdomain}` — **REQUIRED**

---

## 10. Send Verification Email — `POST /auth/send-verification-email`

**Auth:** `Authorization: Bearer {accessToken}` — **REQUIRED**  
**Tenant Header:** `X-Tenant-Subdomain: {subdomain}` — **REQUIRED**

No request body.

---

## Token Info

| Token | Lifetime |
|---|---|
| Access Token (JWT) | 15 minutes |
| Refresh Token | 7 days |

---

## Paths That DON'T Require `X-Tenant-Subdomain` Header

- `POST /api/v1.0/tenants/register`
- `GET /api/v1.0/subscriptions/plans`
- `/health`
- `/swagger`

All other `/api/` endpoints require the `X-Tenant-Subdomain` header or will return **400 Bad Request**.

---

## Frontend Requirements

- **Login page** needs: subdomain field (sent as `X-Tenant-Subdomain` header) + email + password
- **Tenant registration page** needs: company name, subdomain, admin email, admin password, admin first name, admin last name, plan selector (dropdown or plan cards)
- **User registration page** (for existing tenant) needs: email, password, first name, last name — subdomain comes from URL or stored state
- Show **inline validation errors** matching the rules above (password strength indicator, subdomain format preview, etc.)
- After successful **tenant registration**, user is already authenticated — store tokens + subdomain and redirect to dashboard
- After successful **login** or **user registration**, store tokens + subdomain and redirect to dashboard
- Implement **automatic token refresh** — when `accessTokenExpires` is approaching (e.g. < 2 min remaining), call `/auth/refresh-token` to get new tokens silently
- All subsequent API calls must include both `Authorization: Bearer {accessToken}` and `X-Tenant-Subdomain: {subdomain}` headers
- On **401 Unauthorized** response, attempt token refresh; if refresh fails, redirect to login
- Store `subdomain` separately so it persists across login sessions
