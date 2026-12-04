# Deployment Guide — Consumer Complaint and Product Feedback Portal

## 1. Selected Production Architecture (Option A)
- **Web + API Runtime:** Single deployable ASP.NET Core `.NET 10` application (`ConsumerComplaint.Web` hosting MVC Razor views, static assets, and `ConsumerComplaint.API` `/api/v1/*` endpoints) packaged in a multi-stage Linux Docker container (`Dockerfile`).
- **Hosting Provider:** **Render** (`render.yaml` Blueprint) — free/starter Docker web service with managed **Render PostgreSQL**.
- **Why this architecture:**
  - The MVC Razor UI and versioned REST API run cleanly in a single process with shared Identity, SLA background worker, and health checks.
  - Hosting ASP.NET Core MVC on Render via Docker avoids static-host mismatches (e.g., Vercel cannot host ASP.NET Core Razor + EF Core + BackgroundService).
  - Production uses **PostgreSQL** (`Npgsql.EntityFrameworkCore.PostgreSQL` + dedicated `ConsumerComplaint.PostgresMigrations` assembly), keeping SQL Server LocalDB strictly for local Windows development.

## 2. Pre-Deployment Checklist
1. Ensure all tests pass locally:
   ```powershell
   dotnet restore ConsumerComplaintPortal.slnx
   dotnet build ConsumerComplaintPortal.slnx
   dotnet test ConsumerComplaintPortal.slnx
   ```
2. Verify no secrets are committed (`.gitignore` excludes `.env`, `App_Data/`, `bin/`, `obj/`, `appsettings.*.local.json`).
3. Commit and push the repository to your GitHub account (`https://github.com/khana005/...`).

## 3. Deploying to Render (Blueprint or Dashboard)
### Method 1: Render Blueprint (`render.yaml`)
1. Sign in to [Render Dashboard](https://dashboard.render.com/) and connect your GitHub account.
2. Click **New + → Blueprint**, select the repository containing `render.yaml`, and click **Apply**.
3. Render automatically provisions:
   - **PostgreSQL Database:** `consumer-complaint-db` (`consumer_complaint_prod`)
   - **Docker Web Service:** `consumer-complaint-portal` with health check `/health`
4. When prompted for un-synced environment variables, enter:
   - `AdminSeed__Email`: your initial production administrator email
   - `AdminSeed__Password`: a strong administrator password (8+ chars, upper, lower, digit, symbol)
5. Wait for the Docker build and startup migration (`DatabaseSeeder.SeedAsync`) to finish, then verify `https://<your-service>.onrender.com/health` returns `Healthy`.

### Method 2: Manual Render Web Service + Managed PostgreSQL
1. Create a **PostgreSQL** instance on Render and copy its **Internal Database URL**.
2. Create a **Web Service** linked to your GitHub repo with **Language: Docker** (`./Dockerfile`) and **Health Check Path: `/health`**.
3. Configure the environment variables listed in [ProductionConfiguration.md](ProductionConfiguration.md).
4. Deploy and monitor logs to confirm `InitialCreatePostgres` migration applied cleanly.

## 4. Future Redeployment
- Push commits to the tracked GitHub branch; Render automatically rebuilds the Docker image, applies any pending `ConsumerComplaint.PostgresMigrations` migrations on startup (or via CI migration step), and switches traffic only after `/health` passes.
