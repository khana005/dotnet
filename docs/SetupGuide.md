# Setup Guide — Consumer Complaint and Product Feedback Portal

## Prerequisites
- **.NET 10 SDK**
- **Microsoft SQL Server 2022 Express LocalDB** (or SQL Server instance)
- PowerShell / Terminal

## Local Setup Steps

1. **Verify Environment**
   ```powershell
   dotnet --info
   sqllocaldb info
   ```
   Ensure the default LocalDB instance is running:
   ```powershell
   sqllocaldb start MSSQLLocalDB
   ```

2. **Configure Connection String & Secrets**
   In `src/ConsumerComplaint.Web/appsettings.Development.json` (connection string) and `dotnet user-secrets` (JWT signing key):
   ```powershell
   dotnet user-secrets --project src/ConsumerComplaint.Web set "JwtSettings:SigningKey" "YourLocalDevSigningKeyAtLeast32CharactersLong!"
   ```
   ```json
   {
     "ConnectionStrings": {
       "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=ConsumerComplaintDB;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
     }
   }
   ```
   Never store production passwords or JWT signing keys in source control; use environment variables (`JwtSettings__SigningKey`, `ConnectionStrings__DefaultConnection`).

3. **Restore, Build & Apply EF Core Migrations**
   ```powershell
   dotnet tool restore
   dotnet restore ConsumerComplaintPortal.slnx
   dotnet build ConsumerComplaintPortal.slnx
   dotnet ef database update --project src/ConsumerComplaint.Infrastructure --startup-project src/ConsumerComplaint.Web
   ```
   *Note:* On startup, the application applies pending migrations and seeds demo categories, SLA policies, verified companies, products, sample complaints, escalation records, and demo user accounts. Set `Database__SkipStartupMigrationAndSeed=true` to skip this during isolated tests.

4. **Run Automated Tests**
   ```powershell
   dotnet test ConsumerComplaintPortal.slnx
   ```

5. **Run the Application**
   ```powershell
   dotnet run --project src/ConsumerComplaint.Web
   ```
   - Web Portal: `https://localhost:7114` / `http://localhost:5162`
   - Swagger API Docs: `/swagger`

## Seeded Demo Accounts (Development Only)
| Role | Email | Password |
|---|---|---|
| Administrator | `admin@consumerportal.demo` | `Admin@Demo123!` |
| Consumer | `consumer@consumerportal.demo` | `Consumer@Demo123!` |
| Consumer (2) | `ananya.sharma@consumerportal.demo` | `Consumer@Demo123!` |
| Company Rep (Apex Electronics) | `rep.apex@consumerportal.demo` | `Company@Demo123!` |
| Company Rep (MedCore Devices) | `rep.medcore@consumerportal.demo` | `Company@Demo123!` |
| Company Rep (FinSwift Pay) | `rep.finswift@consumerportal.demo` | `Company@Demo123!` |
