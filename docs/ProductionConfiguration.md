# Production Configuration Reference

## 1. Configuration Hierarchy
- `appsettings.json`: Safe structural defaults (empty `DefaultConnection` and `SigningKey`).
- `appsettings.Development.json`: Local Windows development settings (`LocalDB`, Swagger enabled, demo login hints enabled).
- `appsettings.Production.json`: Production defaults (`Database:Provider = PostgreSQL`, JSON console logging, `Swagger:EnabledInProduction = false`, `SeedDemoData:Enabled = false`, `SeedDemoData:ShowLoginHints = false`).
- **Environment Variables** (set in Render Dashboard / `.env` locally, never committed): override all JSON values.

## 2. Required Production Environment Variables
| Variable | Purpose | Notes |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | Runtime environment | Must be `Production` |
| `Database__Provider` | EF Core database provider | Set to `PostgreSQL` |
| `DATABASE_URL` | Render PostgreSQL connection URI | Automatically wired by `render.yaml` (`postgres://...`); converted by `DatabaseConnectionHelper` with `SSL Mode=Require` |
| `JwtSettings__SigningKey` | HMAC-SHA256 JWT signing secret | Minimum 32 random chars (`generateValue: true` in `render.yaml`) |
| `AdminSeed__Email` | Initial Admin account email | Used once at startup if user does not exist |
| `AdminSeed__Password` | Initial Admin account password | Must satisfy Identity complexity rules (8+ chars, upper, lower, digit, special) |

## 3. Optional Environment Variables
| Variable | Default | Purpose |
|---|---|---|
| `Swagger__EnabledInProduction` | `false` | Keep `false` to disable public `/swagger` in production |
| `SeedDemoData__Enabled` | `false` | Keep `false` in production; if enabled for showcase, also set `SeedDemoData__AdminPassword`, `SeedDemoData__ConsumerPassword`, `SeedDemoData__CompanyPassword` |
| `SeedDemoData__ShowLoginHints` | `false` | Keep `false` in production so demo credentials are never shown on `/Account/Login` |
| `Cors__AllowedOrigins` | empty | Semicolon/comma-separated origins if external SPAs call `/api/v1/*` |
| `FileStorage__UploadRootPath` | `/app/App_Data/ComplaintUploads` | Point to a Render Persistent Disk mount (e.g. `/var/data/uploads`) for durable file storage across redeploys |
| `DataProtection__KeyDirectory` | `/app/App_Data/DataProtectionKeys` | Point to a Render Persistent Disk mount (e.g. `/var/data/keys`) so cookies/antiforgery tokens survive container restarts |
| `SlaEngine__ScanIntervalSeconds` | `60` | Background worker interval (clamped 15–3600s) |

## 4. Security Controls Active in Production
- **Forwarding & TLS:** `ForwardedHeadersMiddleware` processes `X-Forwarded-For` and `X-Forwarded-Proto` from Render's edge proxy; HSTS is enabled.
- **Cookies:** `HttpOnly = true`, `SameSite = Lax`, `SecurePolicy = Always` in Production.
- **Rate Limiting:** Fixed-window rate limiters on authentication (`auth`: 20 req/min) and submissions (`submission`: 30 req/min).
- **Security Headers:** `X-Content-Type-Options: nosniff`, `X-Frame-Options: SAMEORIGIN`, `Referrer-Policy: strict-origin-when-cross-origin`.
- **Exception Handling:** Global `ExceptionHandlingMiddleware` logs full exceptions internally and returns sanitized messages + `CorrelationId` only.
- **Health Check:** `/health` verifies both ASP.NET Core runtime and PostgreSQL `ApplicationDbContext` connectivity.
