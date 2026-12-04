# Architecture — Consumer Complaint and Product Feedback Portal

## 1. Overview
The **Consumer Complaint and Product Feedback Portal** is an enterprise-grade, multi-role web application built on **ASP.NET Core (.NET 10 LTS)** following **Clean Architecture** and **SOLID** principles. It separates domain business rules, application use cases, infrastructure persistence/background processing, MVC presentation, and versioned REST APIs.

> **Regulatory Disclaimer:** This platform provides internal consumer complaint tracking, SLA monitoring, and product quality analytics. It is not a legally certified government portal and does not replace mandatory regulatory reporting (such as CDSCO/FDA MedTech vigilance or statutory consumer court filings).

## 2. Solution Structure

```text
ConsumerComplaintPortal/
├── ConsumerComplaintPortal.slnx
├── src/
│   ├── ConsumerComplaint.Domain/          # Core entities, enums, domain exceptions, value objects
│   ├── ConsumerComplaint.Application/     # DTOs, ViewModels, service interfaces, validators, workflow rules
│   ├── ConsumerComplaint.Infrastructure/  # EF Core DbContext, SQL Server migrations, repositories, SLA worker, Identity, file storage, seeders
│   ├── ConsumerComplaint.API/             # Versioned REST API controllers (/api/v1/*), Swagger/OpenAPI, JWT/Cookie auth
│   └── ConsumerComplaint.Web/             # ASP.NET Core MVC Razor UI, custom SLA middleware, dashboards, Chart.js analytics
├── tests/
│   ├── ConsumerComplaint.UnitTests/       # xUnit unit tests (workflow transitions, SLA calculations, duplicate detection, validation)
│   └── ConsumerComplaint.IntegrationTests/# WebApplicationFactory integration & security tests
└── docs/
    ├── Architecture.md
    ├── DatabaseDesign.md
    ├── API_Documentation.md
    └── SetupGuide.md
```

*Note on hosting Web + API together or modularly:* `ConsumerComplaint.Web` references `ConsumerComplaint.API` (as an Application Part) as well as `Application` and `Infrastructure`, enabling both unified hosting (MVC + `/api/v1/*` + `/swagger` in one app) and independent API assembly separation for modular testing and deployment.

## 3. Clean Architecture Layering
- **Domain Layer (`ConsumerComplaint.Domain`):** Zero dependencies on EF Core or ASP.NET Core. Contains rich domain entities (`Complaint`, `Company`, `Product`, `SLAPolicy`, `EscalationHistory`, etc.), domain enums (`ComplaintStatus`, `ComplaintPriority`, `EscalationLevel`, `UserRole`, `IncidentSeverity`), and valid status-transition state machine definitions.
- **Application Layer (`ConsumerComplaint.Application`):** Depends only on `Domain`. Defines service contracts (`IComplaintService`, `IProductReviewService`, `ISlaEvaluationService`, `IAnalyticsService`, `INotificationService`, `IFileStorageService`, `IAuditService`, `IExportService`, `IQrCodeService`), DTOs, pagination models, and workflow rules.
- **Infrastructure Layer (`ConsumerComplaint.Infrastructure`):** Depends on `Application` and `Domain`. Implements `ApplicationDbContext` (SQL Server + ASP.NET Core Identity), EF Core entity configurations, migrations, `SlaEscalationBackgroundService` (`BackgroundService`), `LocalSecureFileStorageService`, `DatabaseSeeder`, and application service implementations.
- **Presentation & API Layers (`ConsumerComplaint.Web` & `ConsumerComplaint.API`):**
  - `ConsumerComplaint.API`: Thin RESTful `/api/v1/*` controllers returning standardized `ApiResponse<T>` envelopes, Swagger/OpenAPI docs, strict DTO mapping (never exposing EF entities).
  - `ConsumerComplaint.Web`: Razor MVC consumer complaint workflows, Identity cookie login, role-restricted company/admin dashboards, `SlaMonitoringMiddleware`, global exception handler, rate limiting, security headers, anti-forgery protection, and responsive Bootstrap UI.

## 4. SLA-Based Automatic Escalation Architecture
To guarantee reliability independent of incoming HTTP traffic:
1. **Background Worker (`SlaEscalationBackgroundService`):**
   - Runs as an `IHostedService` (`BackgroundService`) using `PeriodicTimer` (configurable interval, e.g., every 1 minute).
   - Evaluates UTC timestamps against `Complaint.SlaDeadlineUtc`.
   - Emits approaching-deadline warnings (e.g., when <= 25% of SLA window remains) without duplicating notifications (`SlaWarningSent` / `EscalationHistory` checks).
   - Escalates overdue unresolved complaints through `EscalationLevel` (`Level1_Representative` -> `Level2_SeniorManager` -> `Level3_PlatformAdmin`), sets status to `Escalated` when overdue, records `EscalationHistory`, writes `AuditLog`, and dispatches notifications to assigned company representatives and administrators.
   - Uses resilient per-complaint try/catch with retry tracking and structured logging.
2. **Custom SLA Middleware (`SlaMonitoringMiddleware`):**
   - Generates and attaches `X-Correlation-ID` to every request/response and logging scope.
   - Measures request processing duration (`X-Response-Time-Ms`).
   - Attaches SLA runtime telemetry headers (`X-SLA-Engine-Status`, `X-SLA-Last-Scan-Utc`, `X-SLA-Active-Overdue`) from `ISlaMonitorState` (thread-safe singleton state updated by the background worker, avoiding blocking DB polling inside middleware).
   - Populates `HttpContext.Items` for downstream controllers/views.

## 5. Security & Privacy Architecture
- **Authentication & RBAC:** ASP.NET Core Identity (`Consumer`, `CompanyRepresentative`, `Admin`) with PBKDF2 password hashing, lockout protection, secure cookies (`HttpOnly`, `SameSite=Lax/Strict`), plus JWT Bearer support for `/api/v1/*` clients alongside Cookie auth.
- **Authorization:** `[Authorize(Roles = ...)]` on all MVC and API endpoints; resource-level ownership checks ensuring consumers only see their own complaints, representatives only see their company's complaints, and internal company notes (`IsInternalNote = true`) are strictly filtered out from consumer queries and DTOs.
- **Input & Upload Safety:** Extension allowlist (`.jpg`, `.jpeg`, `.png`, `.pdf`, `.mp4`, `.webp`), MIME/magic-byte signature validation, 10 MB per-file limit, randomized GUID storage filenames outside `wwwroot`, authorized download endpoint (`/Attachments/Download/{id}`).
- **Web Hardening:** Anti-forgery tokens on MVC POST forms, ASP.NET Core Rate Limiting (`FixedWindow` for auth/submissions), centralized exception handling hiding stack traces in production, security response headers (`X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`).
- **Public Analytics Privacy:** Public analytics endpoints aggregate anonymized counts and averages only; zero PII, zero internal notes, zero attachment metadata exposed, and demo/seed data is explicitly badged.
