# REST API Documentation (v1)

Base URL: `/api/v1`  
Interactive OpenAPI / Swagger UI: `/swagger`

All API responses use a consistent envelope:
```json
{
  "success": true,
  "message": "Operation completed successfully.",
  "data": {},
  "errors": [],
  "correlationId": "..."
}
```

## Authentication
Supports both Cookie Authentication (browser sessions) and JWT Bearer Authentication (`Authorization: Bearer <token>`).

- `POST /api/v1/auth/register` — Register a new Consumer account; returns JWT + user profile summary.
- `POST /api/v1/auth/login` — Authenticate with email and password; returns JWT token, expiration, and roles.
- `GET /api/v1/auth/me` — Get current authenticated user info and role.

## Complaints
- `POST /api/v1/complaints` `[Authorize(Roles = "Consumer")]` — Submit a new complaint (with optional MedTech device fields, duplicate check metadata). Returns `201 Created` with unique reference ID and SLA deadline.
- `GET /api/v1/complaints/my` `[Authorize(Roles = "Consumer")]` — Paginated list of complaints filed by the current consumer, with status/category/search filters.
- `GET /api/v1/complaints/{id}` `[Authorize]` — Retrieve full complaint details (enforcing role/ownership authorization; internal company notes are never returned to consumers).
- `GET /api/v1/complaints/track/{referenceNumber}` `[AllowAnonymous]` — Public sanitized tracking summary (reference number, current status, timeline milestones without PII or private messages).
- `GET /api/v1/complaints` `[Authorize(Roles = "Admin,CompanyRepresentative")]` — Paginated, filterable, sortable complaint list (scoped to the rep's company for `CompanyRepresentative`).
- `PUT /api/v1/complaints/{id}` `[Authorize(Roles = "Admin,CompanyRepresentative")]` — Update complaint status (validated against workflow state machine) and resolution summary.
- `POST /api/v1/complaints/{id}/messages` `[Authorize]` — Post a consumer/company reply (or internal company note for `CompanyRepresentative`/`Admin` only).
- `POST /api/v1/complaints/{id}/escalate` `[Authorize(Roles = "Consumer,CompanyRepresentative,Admin")]` — Request or trigger complaint escalation with reason.
- `POST /api/v1/complaints/{id}/resolve` `[Authorize(Roles = "CompanyRepresentative,Admin")]` — Propose or mark resolution and optionally record corrective actions.
- `POST /api/v1/complaints/{id}/reopen` `[Authorize(Roles = "Consumer")]` — Reopen an eligible resolved/closed complaint.
- `POST /api/v1/complaints/{id}/feedback` `[Authorize(Roles = "Consumer")]` — Submit resolution rating (1–5) and feedback.

## Companies & Products
- `GET /api/v1/companies` `[AllowAnonymous]` — List verified active companies with public resolution metrics.
- `GET /api/v1/companies/{id}/products` `[AllowAnonymous]` — List products/services for a company.
- `GET /api/v1/companies/{id}/complaints` `[Authorize(Roles = "CompanyRepresentative,Admin")]` — Get complaints for a company (reps restricted to their own `CompanyId`).
- `GET /api/v1/products/{productId}/reviews` `[AllowAnonymous]` — Read public product reviews without reviewer PII.
- `POST /api/v1/products/{productId}/reviews` `[Authorize(Roles = "Consumer")]` — Submit one product review, tied to the consumer's own complaint after a resolution is proposed.

## Public Analytics (Anonymized Aggregated Data Only)
- `GET /api/v1/analytics/overview` `[AllowAnonymous]` — Total, resolved, pending, escalated counts, SLA compliance %, average resolution hours (explicitly flagged as containing demo/seed data where applicable).
- `GET /api/v1/analytics/trends` `[AllowAnonymous]` — Monthly complaint and resolution trends (`months`, `categoryId`, `from`, `to` filters).
- `GET /api/v1/analytics/categories` `[AllowAnonymous]` — Category distribution and top complaint categories.
- `GET /api/v1/analytics/companies` `[AllowAnonymous]` — Anonymized company comparison and leaderboard metrics.

## Administration
- `GET /api/v1/admin/dashboard` `[Authorize(Roles = "Admin")]` — Global platform metrics, overdue counts, escalation summary, recent audit entries.
- `GET /api/v1/admin/escalations` `[Authorize(Roles = "Admin")]` — Escalated and overdue complaints list + escalation history.
- `PUT /api/v1/admin/complaints/{id}/assign` `[Authorize(Roles = "Admin")]` — Assign complaint to an administrator or company representative.
- `GET /api/v1/admin/sla-policies` `[Authorize(Roles = "Admin")]` — View SLA policies.
- `PUT /api/v1/admin/sla-policies/{id}` `[Authorize(Roles = "Admin")]` — Update SLA policy hours and thresholds.
- `POST /api/v1/admin/sla-scan` `[Authorize(Roles = "Admin")]` — Manually trigger an immediate SLA evaluation cycle.
