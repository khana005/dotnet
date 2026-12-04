using ConsumerComplaint.Domain.Entities;
using ConsumerComplaint.Domain.Enums;
using ConsumerComplaint.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ConsumerComplaint.Infrastructure.Persistence;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(IServiceProvider services, bool runMigrations = true)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var config = scope.ServiceProvider.GetService<IConfiguration>();
        var env = scope.ServiceProvider.GetService<IHostEnvironment>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseSeeder");

        var isSqlite = string.Equals(db.Database.ProviderName, "Microsoft.EntityFrameworkCore.Sqlite", StringComparison.OrdinalIgnoreCase);
        if (isSqlite)
        {
            await db.Database.EnsureCreatedAsync();
        }
        else if (runMigrations && db.Database.IsRelational())
        {
            await db.Database.MigrateAsync();
        }
        else if (!db.Database.IsRelational())
        {
            await db.Database.EnsureCreatedAsync();
        }

        // 1. Always ensure canonical Roles
        foreach (var role in UserRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        // 2. Always ensure baseline SLA Policies, Categories, and Platform Settings
        if (!await db.SLAPolicies.AnyAsync())
        {
            db.SLAPolicies.AddRange(
                new SLAPolicy { Name = "Critical Priority SLA (Default)", Priority = ComplaintPriority.Critical, ResolutionHours = 24, WarningThresholdPercent = 75, EscalationIntervalHours = 12, Description = "24-hour resolution target for critical safety or financial loss complaints." },
                new SLAPolicy { Name = "High Priority SLA (Default)", Priority = ComplaintPriority.High, ResolutionHours = 48, WarningThresholdPercent = 75, EscalationIntervalHours = 24, Description = "48-hour resolution target for major product defects or billing errors." },
                new SLAPolicy { Name = "Medium Priority SLA (Default)", Priority = ComplaintPriority.Medium, ResolutionHours = 72, WarningThresholdPercent = 75, EscalationIntervalHours = 24, Description = "72-hour resolution target for standard product/service issues." },
                new SLAPolicy { Name = "Low Priority SLA (Default)", Priority = ComplaintPriority.Low, ResolutionHours = 120, WarningThresholdPercent = 80, EscalationIntervalHours = 48, Description = "120-hour resolution target for minor feedback or documentation inquiries." }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.ComplaintCategories.AnyAsync())
        {
            var catElectronics = new ComplaintCategory { Name = "Consumer Electronics", Description = "Smartphones, laptops, appliances, and hardware defects.", IconCss = "bi-cpu", DefaultPriority = ComplaintPriority.High };
            var catMedTech = new ComplaintCategory { Name = "Medical Devices & MedTech", Description = "Internal tracking for medical devices (does not replace regulatory reporting).", IconCss = "bi-heart-pulse", DefaultPriority = ComplaintPriority.Critical, IsMedTechCategory = true };
            var catFinTech = new ComplaintCategory { Name = "Digital Banking & FinTech", Description = "Failed transactions, unauthorized charges, and wallet disputes.", IconCss = "bi-credit-card", DefaultPriority = ComplaintPriority.Critical };
            var catEcom = new ComplaintCategory { Name = "E-Commerce & Delivery", Description = "Damaged shipments, counterfeit items, and delayed refunds.", IconCss = "bi-box-seam", DefaultPriority = ComplaintPriority.Medium };
            var catTelecom = new ComplaintCategory { Name = "Telecom & Broadband", Description = "Service outages, overbilling, and plan mis-selling.", IconCss = "bi-wifi", DefaultPriority = ComplaintPriority.Medium };

            db.ComplaintCategories.AddRange(catElectronics, catMedTech, catFinTech, catEcom, catTelecom);
            await db.SaveChangesAsync();

            db.ComplaintCategories.AddRange(
                new ComplaintCategory { Name = "Battery & Thermal Hazard", ParentCategoryId = catElectronics.Id, IconCss = "bi-battery-charging", DefaultPriority = ComplaintPriority.Critical },
                new ComplaintCategory { Name = "Warranty Denial", ParentCategoryId = catElectronics.Id, IconCss = "bi-shield-exclamation", DefaultPriority = ComplaintPriority.High },
                new ComplaintCategory { Name = "Sensor Calibration Failure", ParentCategoryId = catMedTech.Id, IconCss = "bi-activity", DefaultPriority = ComplaintPriority.Critical, IsMedTechCategory = true },
                new ComplaintCategory { Name = "UPI / Card Double Debit", ParentCategoryId = catFinTech.Id, IconCss = "bi-cash-coin", DefaultPriority = ComplaintPriority.Critical },
                new ComplaintCategory { Name = "Damaged Parcel / Missing Item", ParentCategoryId = catEcom.Id, IconCss = "bi-truck", DefaultPriority = ComplaintPriority.Medium }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.PlatformSettings.AnyAsync())
        {
            db.PlatformSettings.AddRange(
                new PlatformSetting { SettingKey = "SlaAutoEscalationEnabled", SettingValue = "true", Description = "Enables automatic SLA breach escalation in the background worker." },
                new PlatformSetting { SettingKey = "MaxEvidenceUploadMb", SettingValue = "10", Description = "Maximum upload file size per attachment in megabytes." },
                new PlatformSetting { SettingKey = "AllowConsumerReopenDays", SettingValue = "30", Description = "Days after resolution during which consumers can reopen complaints." },
                new PlatformSetting { SettingKey = "PortalEnvironmentNotice", SettingValue = env?.IsDevelopment() == true ? "Development Showcase Mode" : "Production Mode", Description = "Active portal environment notice." }
            );
            await db.SaveChangesAsync();
        }

        // 3. Optional initial Admin via environment variables (safe for Production)
        var envAdminEmail = config?["AdminSeed:Email"];
        var envAdminPassword = config?["AdminSeed:Password"];
        if (!string.IsNullOrWhiteSpace(envAdminEmail) && !string.IsNullOrWhiteSpace(envAdminPassword))
        {
            await EnsureUserAsync(userManager, envAdminEmail.Trim(), "Platform Administrator", envAdminPassword, UserRoles.Admin);
        }

        // 4. Demo Users, Companies, Products, and Sample Complaints (Development or explicit SeedDemoData:Enabled=true)
        var isDev = env?.IsDevelopment() == true;
        var seedDemoEnabled = isDev || (config?.GetValue<bool>("SeedDemoData:Enabled") ?? false);
        if (!seedDemoEnabled)
        {
            logger.LogInformation("Production mode: baseline roles, categories, and SLA policies verified; demo accounts skipped.");
            return;
        }

        var adminPwd = config?["SeedDemoData:AdminPassword"] ?? (isDev ? "Admin@Demo123!" : throw new InvalidOperationException("SeedDemoData:AdminPassword must be set when SeedDemoData:Enabled is true outside Development."));
        var consumerPwd = config?["SeedDemoData:ConsumerPassword"] ?? (isDev ? "Consumer@Demo123!" : throw new InvalidOperationException("SeedDemoData:ConsumerPassword must be set when SeedDemoData:Enabled is true outside Development."));
        var companyPwd = config?["SeedDemoData:CompanyPassword"] ?? (isDev ? "Company@Demo123!" : throw new InvalidOperationException("SeedDemoData:CompanyPassword must be set when SeedDemoData:Enabled is true outside Development."));

        var adminUser = await EnsureUserAsync(userManager, "admin@consumerportal.demo", "Platform Administrator", adminPwd, UserRoles.Admin);
        var consumer1User = await EnsureUserAsync(userManager, "consumer@consumerportal.demo", "Aarav Mehta", consumerPwd, UserRoles.Consumer);
        var consumer2User = await EnsureUserAsync(userManager, "ananya.sharma@consumerportal.demo", "Ananya Sharma", consumerPwd, UserRoles.Consumer);

        var repApexUser = await EnsureUserAsync(userManager, "rep.apex@consumerportal.demo", "Rohan Kulkarni", companyPwd, UserRoles.CompanyRepresentative);
        var repMedCoreUser = await EnsureUserAsync(userManager, "rep.medcore@consumerportal.demo", "Dr. Priya Nair", companyPwd, UserRoles.CompanyRepresentative);
        var repFinSwiftUser = await EnsureUserAsync(userManager, "rep.finswift@consumerportal.demo", "Vikram Desai", companyPwd, UserRoles.CompanyRepresentative);

        var consumer1 = await db.ConsumerProfiles.FirstOrDefaultAsync(c => c.UserId == consumer1User.Id);
        if (consumer1 is null)
        {
            consumer1 = new ConsumerProfile
            {
                UserId = consumer1User.Id,
                FullName = consumer1User.FullName,
                Email = consumer1User.Email!,
                PhoneNumber = "+91-9876543210",
                AddressLine = "42 MG Road, Indiranagar",
                City = "Bengaluru",
                State = "Karnataka",
                PostalCode = "560038"
            };
            db.ConsumerProfiles.Add(consumer1);
        }

        var consumer2 = await db.ConsumerProfiles.FirstOrDefaultAsync(c => c.UserId == consumer2User.Id);
        if (consumer2 is null)
        {
            consumer2 = new ConsumerProfile
            {
                UserId = consumer2User.Id,
                FullName = consumer2User.FullName,
                Email = consumer2User.Email!,
                PhoneNumber = "+91-9811223344",
                AddressLine = "18 Connaught Circus",
                City = "New Delhi",
                State = "Delhi",
                PostalCode = "110001"
            };
            db.ConsumerProfiles.Add(consumer2);
        }

        await db.SaveChangesAsync();

        // 6. Companies, Representatives & Products
        if (!await db.Companies.AnyAsync())
        {
            var apex = new Company
            {
                Name = "Apex Electronics Ltd. (Demo)",
                RegistrationNumber = "CIN-DEMO-APEX-001",
                Industry = "Consumer Electronics",
                SupportEmail = "support@apexelectronics.demo",
                SupportPhone = "1800-102-2739",
                WebsiteUrl = "https://apexelectronics.demo",
                HeadquartersCity = "Bengaluru",
                Description = "Manufacturer of laptops, smart wearables, and home appliances.",
                IsVerified = true,
                VerifiedAtUtc = DateTime.UtcNow.AddMonths(-6)
            };

            var medCore = new Company
            {
                Name = "MedCore Diagnostics Inc. (Demo)",
                RegistrationNumber = "CIN-DEMO-MEDC-002",
                Industry = "MedTech & Healthcare Devices",
                SupportEmail = "vigilance@medcore.demo",
                SupportPhone = "1800-209-6332",
                WebsiteUrl = "https://medcore.demo",
                HeadquartersCity = "Hyderabad",
                Description = "Diagnostic monitors, glucose meters, and portable patient sensors.",
                IsVerified = true,
                VerifiedAtUtc = DateTime.UtcNow.AddMonths(-5)
            };

            var finSwift = new Company
            {
                Name = "FinSwift Payments Pvt. Ltd. (Demo)",
                RegistrationNumber = "CIN-DEMO-FINS-003",
                Industry = "FinTech & Digital Payments",
                SupportEmail = "grievance@finswift.demo",
                SupportPhone = "1800-419-3467",
                WebsiteUrl = "https://finswift.demo",
                HeadquartersCity = "Mumbai",
                Description = "Digital wallet, UPI payments, and merchant settlement platform.",
                IsVerified = true,
                VerifiedAtUtc = DateTime.UtcNow.AddMonths(-4)
            };

            var novaCart = new Company
            {
                Name = "NovaCart Retail Corp. (Demo)",
                RegistrationNumber = "CIN-DEMO-NOVA-004",
                Industry = "E-Commerce",
                SupportEmail = "care@novacart.demo",
                HeadquartersCity = "Gurugram",
                Description = "Online marketplace awaiting administrator verification.",
                IsVerified = false
            };

            db.Companies.AddRange(apex, medCore, finSwift, novaCart);
            await db.SaveChangesAsync();

            var repApex = new CompanyRepresentative { UserId = repApexUser.Id, CompanyId = apex.Id, FullName = repApexUser.FullName, Email = repApexUser.Email!, JobTitle = "Lead Quality Engineer", Department = "Hardware Escalations", IsLeadRepresentative = true };
            var repMed = new CompanyRepresentative { UserId = repMedCoreUser.Id, CompanyId = medCore.Id, FullName = repMedCoreUser.FullName, Email = repMedCoreUser.Email!, JobTitle = "MedTech Quality Assurance Lead", Department = "Device Safety", IsLeadRepresentative = true };
            var repFin = new CompanyRepresentative { UserId = repFinSwiftUser.Id, CompanyId = finSwift.Id, FullName = repFinSwiftUser.FullName, Email = repFinSwiftUser.Email!, JobTitle = "Grievance Redressal Officer", Department = "Payment Disputes", IsLeadRepresentative = true };

            db.CompanyRepresentatives.AddRange(repApex, repMed, repFin);
            await db.SaveChangesAsync();

            var cats = await db.ComplaintCategories.Where(c => c.ParentCategoryId == null).ToListAsync();
            var catElec = cats.First(c => c.Name.Contains("Electronics"));
            var catMed = cats.First(c => c.IsMedTechCategory);
            var catFin = cats.First(c => c.Name.Contains("Banking"));
            var catEcom = cats.First(c => c.Name.Contains("E-Commerce"));

            db.Products.AddRange(
                new Product { CompanyId = apex.Id, CategoryId = catElec.Id, Name = "ApexBook Pro 15 Laptop", SkuOrModel = "APX-LP-2026", ManufacturerName = "Apex Electronics Ltd." },
                new Product { CompanyId = apex.Id, CategoryId = catElec.Id, Name = "ApexPulse SmartWatch X", SkuOrModel = "APX-SW-400", ManufacturerName = "Apex Electronics Ltd." },
                new Product { CompanyId = medCore.Id, CategoryId = catMed.Id, Name = "GlucoTrack Continuous Monitor", SkuOrModel = "MC-CGM-900", IsMedicalDevice = true, ManufacturerName = "MedCore Diagnostics Inc." },
                new Product { CompanyId = medCore.Id, CategoryId = catMed.Id, Name = "OxySense Pulse Oximeter Pro", SkuOrModel = "MC-POX-210", IsMedicalDevice = true, ManufacturerName = "MedCore Diagnostics Inc." },
                new Product { CompanyId = finSwift.Id, CategoryId = catFin.Id, Name = "FinSwift UPI & Wallet App", SkuOrModel = "FS-PAY-V4", ManufacturerName = "FinSwift Payments Pvt. Ltd." },
                new Product { CompanyId = novaCart.Id, CategoryId = catEcom.Id, Name = "NovaCart Express Fulfillment", SkuOrModel = "NC-EXP-01", ManufacturerName = "NovaCart Retail Corp." }
            );
            await db.SaveChangesAsync();
        }

        // 8. Seed Realistic Multi-Month Complaints for Trends, Escalation & Workflows
        if (!await db.Complaints.AnyAsync())
        {
            var now = DateTime.UtcNow;
            var companies = await db.Companies.ToListAsync();
            var products = await db.Products.ToListAsync();
            var reps = await db.CompanyRepresentatives.ToListAsync();
            var categories = await db.ComplaintCategories.ToListAsync();

            var apex = companies.First(c => c.RegistrationNumber == "CIN-DEMO-APEX-001");
            var medCore = companies.First(c => c.RegistrationNumber == "CIN-DEMO-MEDC-002");
            var finSwift = companies.First(c => c.RegistrationNumber == "CIN-DEMO-FINS-003");

            var repApex = reps.First(r => r.CompanyId == apex.Id);
            var repMed = reps.First(r => r.CompanyId == medCore.Id);
            var repFin = reps.First(r => r.CompanyId == finSwift.Id);

            var pLaptop = products.First(p => p.SkuOrModel == "APX-LP-2026");
            var pWatch = products.First(p => p.SkuOrModel == "APX-SW-400");
            var pGluco = products.First(p => p.SkuOrModel == "MC-CGM-900");
            var pOxy = products.First(p => p.SkuOrModel == "MC-POX-210");
            var pWallet = products.First(p => p.SkuOrModel == "FS-PAY-V4");

            var catElec = categories.First(c => c.Name.Contains("Consumer Electronics"));
            var subBattery = categories.First(c => c.Name.Contains("Battery"));
            var catMed = categories.First(c => c.Name.Contains("Medical Devices"));
            var subSensor = categories.First(c => c.Name.Contains("Sensor"));
            var catFin = categories.First(c => c.Name.Contains("Digital Banking"));
            var subUpi = categories.First(c => c.Name.Contains("Double Debit"));

            var seedComplaints = new List<Complaint>();

            // Historical resolved complaints across past 5 months for rich Chart.js trends
            for (int m = 5; m >= 1; m--)
            {
                var created = now.AddMonths(-m).AddDays(-3);
                var resolvedAt = created.AddHours(28 + m * 4);
                seedComplaints.Add(new Complaint
                {
                    ReferenceNumber = $"CMP-{created:yyyy}-{100 + (6 - m):D6}",
                    ConsumerId = m % 2 == 0 ? consumer1.Id : consumer2.Id,
                    CompanyId = m % 3 == 0 ? finSwift.Id : (m % 2 == 0 ? apex.Id : medCore.Id),
                    ProductId = m % 3 == 0 ? pWallet.Id : (m % 2 == 0 ? pLaptop.Id : pOxy.Id),
                    CategoryId = m % 3 == 0 ? catFin.Id : (m % 2 == 0 ? catElec.Id : catMed.Id),
                    AssignedRepresentativeId = m % 3 == 0 ? repFin.Id : (m % 2 == 0 ? repApex.Id : repMed.Id),
                    Title = $"Sample resolved case #{6 - m}: {(m % 3 == 0 ? "UPI settlement delay" : m % 2 == 0 ? "Charger adapter overheating" : "Display calibration drift")}",
                    Description = "Seeded demonstration complaint showing historical resolution timelines, SLA compliance, and consumer satisfaction ratings.",
                    Priority = m % 2 == 0 ? ComplaintPriority.High : ComplaintPriority.Medium,
                    Status = ComplaintStatus.Closed,
                    PurchaseDate = created.AddDays(-14),
                    PurchaseAmount = 149.99m + m * 50,
                    InvoiceNumber = $"INV-DEMO-2026-{500 + m}",
                    CreatedAtUtc = created,
                    UpdatedAtUtc = resolvedAt,
                    SlaDeadlineUtc = created.AddHours(48),
                    ResolvedAtUtc = resolvedAt,
                    ClosedAtUtc = resolvedAt.AddHours(4),
                    ResolutionSummary = "Verified issue and issued replacement/refund within SLA window.",
                    DeviceModel = m % 3 == 1 ? "MC-POX-210" : null,
                    BatchLotNumber = m % 3 == 1 ? "LOT-MC-8842" : null,
                    ManufacturerName = m % 3 == 1 ? "MedCore Diagnostics Inc." : null,
                    IncidentSeverity = m % 3 == 1 ? IncidentSeverity.Low : IncidentSeverity.None,
                    StatusHistory =
                    {
                        new ComplaintStatusHistory { FromStatus = null, ToStatus = ComplaintStatus.Submitted, ChangedByUserId = consumer1User.Id, ActorName = consumer1.FullName, ActorRole = UserRoles.Consumer, Comments = "Submitted via portal.", ChangedAtUtc = created },
                        new ComplaintStatusHistory { FromStatus = ComplaintStatus.Submitted, ToStatus = ComplaintStatus.Acknowledged, ChangedByUserId = repApexUser.Id, ActorName = "Company Representative", ActorRole = UserRoles.CompanyRepresentative, Comments = "Assigned to quality review.", ChangedAtUtc = created.AddHours(3) },
                        new ComplaintStatusHistory { FromStatus = ComplaintStatus.Acknowledged, ToStatus = ComplaintStatus.Resolved, ChangedByUserId = repApexUser.Id, ActorName = "Company Representative", ActorRole = UserRoles.CompanyRepresentative, Comments = "Replacement dispatched.", ChangedAtUtc = resolvedAt },
                        new ComplaintStatusHistory { FromStatus = ComplaintStatus.Resolved, ToStatus = ComplaintStatus.Closed, ChangedByUserId = consumer1User.Id, ActorName = consumer1.FullName, ActorRole = UserRoles.Consumer, Comments = "Confirmed resolution.", ChangedAtUtc = resolvedAt.AddHours(4) }
                    },
                    Feedback = new ComplaintFeedback
                    {
                        ConsumerId = m % 2 == 0 ? consumer1.Id : consumer2.Id,
                        Rating = m == 2 ? 4 : 5,
                        ResponseSpeedRating = 5,
                        Comments = "Prompt and transparent resolution (demo feedback).",
                        WouldRecommend = true
                    }
                });
            }

            // Active Investigation complaint (MedTech)
            var medCreated = now.AddHours(-18);
            seedComplaints.Add(new Complaint
            {
                ReferenceNumber = $"CMP-{now:yyyy}-000201",
                ConsumerId = consumer1.Id,
                CompanyId = medCore.Id,
                ProductId = pGluco.Id,
                CategoryId = catMed.Id,
                SubcategoryId = subSensor.Id,
                AssignedRepresentativeId = repMed.Id,
                Title = "GlucoTrack CGM intermittent false-low glucose alerts",
                Description = "Sensor batch LOT-CGM-2026-B4 triggered repeated false-low readings (>35 mg/dL deviation against fingerstick reference) after 36 hours of wear.",
                Priority = ComplaintPriority.Critical,
                Status = ComplaintStatus.InvestigationInProgress,
                PurchaseDate = now.AddDays(-10),
                PurchaseAmount = 299.00m,
                InvoiceNumber = "INV-MED-90412",
                CreatedAtUtc = medCreated,
                SlaDeadlineUtc = medCreated.AddHours(24), // Approaching SLA!
                DeviceModel = "GlucoTrack CGM-900",
                BatchLotNumber = "LOT-CGM-2026-B4",
                ManufacturerName = "MedCore Diagnostics Inc.",
                IncidentSeverity = IncidentSeverity.Serious,
                StatusHistory =
                {
                    new ComplaintStatusHistory { FromStatus = null, ToStatus = ComplaintStatus.Submitted, ChangedByUserId = consumer1User.Id, ActorName = consumer1.FullName, ActorRole = UserRoles.Consumer, Comments = "Filed with device lot details.", ChangedAtUtc = medCreated },
                    new ComplaintStatusHistory { FromStatus = ComplaintStatus.Submitted, ToStatus = ComplaintStatus.Acknowledged, ChangedByUserId = repMedCoreUser.Id, ActorName = repMedCoreUser.FullName, ActorRole = UserRoles.CompanyRepresentative, Comments = "Prioritized for MedTech QA lab analysis.", ChangedAtUtc = medCreated.AddHours(2) },
                    new ComplaintStatusHistory { FromStatus = ComplaintStatus.Acknowledged, ToStatus = ComplaintStatus.InvestigationInProgress, ChangedByUserId = repMedCoreUser.Id, ActorName = repMedCoreUser.FullName, ActorRole = UserRoles.CompanyRepresentative, Comments = "Batch telemetry audit initiated.", ChangedAtUtc = medCreated.AddHours(5) }
                },
                Messages =
                {
                    new ComplaintMessage { SenderUserId = repMedCoreUser.Id, SenderName = repMedCoreUser.FullName, SenderRole = UserRoles.CompanyRepresentative, MessageText = "We have flagged batch LOT-CGM-2026-B4 for immediate calibration verification. Please refrain from relying solely on this sensor until replacement arrives.", IsInternalNote = false },
                    new ComplaintMessage { SenderUserId = repMedCoreUser.Id, SenderName = repMedCoreUser.FullName, SenderRole = UserRoles.CompanyRepresentative, MessageText = "INTERNAL QA NOTE: 3 similar reports linked to LOT-CGM-2026-B4; escalate to firmware QA team.", IsInternalNote = true }
                },
                CorrectiveActions =
                {
                    new CorrectiveAction { RecordedByRepresentativeId = repMed.Id, RootCauseAnalysis = "Suspected adhesive hydrogel moisture ingress affecting enzyme strip stability.", ActionPlan = "Quarantine remaining inventory of LOT-CGM-2026-B4 and dispatch replacement unit.", PreventiveMeasures = "Add secondary moisture barrier seal check on packaging line 3.", TargetCompletionUtc = now.AddDays(3) }
                }
            });

            // Overdue Escalated complaint (FinTech)
            var finCreated = now.AddHours(-38);
            seedComplaints.Add(new Complaint
            {
                ReferenceNumber = $"CMP-{now:yyyy}-000202",
                ConsumerId = consumer2.Id,
                CompanyId = finSwift.Id,
                ProductId = pWallet.Id,
                CategoryId = catFin.Id,
                SubcategoryId = subUpi.Id,
                AssignedRepresentativeId = repFin.Id,
                Title = "Duplicate UPI debit of $420 not auto-reversed within 24 hours",
                Description = "Transaction UTR 628199044112 failed at merchant terminal but debited twice from linked bank account.",
                Priority = ComplaintPriority.Critical,
                Status = ComplaintStatus.Escalated,
                EscalationLevel = EscalationLevel.Level2_SeniorManager,
                LastEscalatedAtUtc = now.AddHours(-4),
                SlaWarningSent = true,
                PurchaseDate = now.AddDays(-2),
                PurchaseAmount = 420.00m,
                InvoiceNumber = "UTR-628199044112",
                CreatedAtUtc = finCreated,
                SlaDeadlineUtc = finCreated.AddHours(24), // Overdue!
                StatusHistory =
                {
                    new ComplaintStatusHistory { FromStatus = null, ToStatus = ComplaintStatus.Submitted, ChangedByUserId = consumer2User.Id, ActorName = consumer2.FullName, ActorRole = UserRoles.Consumer, Comments = "Submitted urgent payment dispute.", ChangedAtUtc = finCreated },
                    new ComplaintStatusHistory { FromStatus = ComplaintStatus.Submitted, ToStatus = ComplaintStatus.Escalated, ChangedByUserId = "SYSTEM_SLA_ENGINE", ActorName = "Automated SLA Engine", ActorRole = "System", Comments = "Automatically escalated after 24h SLA deadline expired.", ChangedAtUtc = finCreated.AddHours(25) }
                },
                Escalations =
                {
                    new EscalationHistory { FromLevel = EscalationLevel.None, ToLevel = EscalationLevel.Level1_Representative, Reason = "Automatic SLA breach escalation.", IsAutomatic = true, NotifiedRoles = UserRoles.CompanyRepresentative, EscalatedAtUtc = finCreated.AddHours(24).AddMinutes(5) },
                    new EscalationHistory { FromLevel = EscalationLevel.Level1_Representative, ToLevel = EscalationLevel.Level2_SeniorManager, Reason = "Unresolved 12h after Level 1 escalation.", IsAutomatic = true, NotifiedRoles = $"{UserRoles.CompanyRepresentative},{UserRoles.Admin}", EscalatedAtUtc = now.AddHours(-4) }
                }
            });

            // Overdue Submitted complaint (Apex Electronics) — ready for background worker to catch & escalate on first scan!
            var apexOverdueCreated = now.AddHours(-52);
            seedComplaints.Add(new Complaint
            {
                ReferenceNumber = $"CMP-{now:yyyy}-000203",
                ConsumerId = consumer1.Id,
                CompanyId = apex.Id,
                ProductId = pLaptop.Id,
                CategoryId = catElec.Id,
                SubcategoryId = subBattery.Id,
                AssignedRepresentativeId = repApex.Id,
                Title = "ApexBook Pro 15 USB-C charging port sparks and thermal throttling",
                Description = "Device reaches 96C near left Thunderbolt port within 10 minutes of charging with original 100W adapter.",
                Priority = ComplaintPriority.High,
                Status = ComplaintStatus.Acknowledged,
                PurchaseDate = now.AddDays(-25),
                PurchaseAmount = 1399.00m,
                InvoiceNumber = "INV-APX-77102",
                CreatedAtUtc = apexOverdueCreated,
                SlaDeadlineUtc = apexOverdueCreated.AddHours(48), // 4 hours overdue!
                SlaWarningSent = true,
                StatusHistory =
                {
                    new ComplaintStatusHistory { FromStatus = null, ToStatus = ComplaintStatus.Submitted, ChangedByUserId = consumer1User.Id, ActorName = consumer1.FullName, ActorRole = UserRoles.Consumer, Comments = "Submitted thermal hazard complaint.", ChangedAtUtc = apexOverdueCreated },
                    new ComplaintStatusHistory { FromStatus = ComplaintStatus.Submitted, ToStatus = ComplaintStatus.Acknowledged, ChangedByUserId = repApexUser.Id, ActorName = repApexUser.FullName, ActorRole = UserRoles.CompanyRepresentative, Comments = "Logged for hardware diagnostics.", ChangedAtUtc = apexOverdueCreated.AddHours(6) }
                }
            });

            // Additional Info Required complaint
            var watchCreated = now.AddHours(-14);
            seedComplaints.Add(new Complaint
            {
                ReferenceNumber = $"CMP-{now:yyyy}-000204",
                ConsumerId = consumer1.Id,
                CompanyId = apex.Id,
                ProductId = pWatch.Id,
                CategoryId = catElec.Id,
                AssignedRepresentativeId = repApex.Id,
                Title = "ApexPulse SmartWatch X OLED screen flicker after firmware 2.4",
                Description = "Screen flickers continuously whenever always-on display is enabled.",
                Priority = ComplaintPriority.Medium,
                Status = ComplaintStatus.AdditionalInformationRequired,
                PurchaseDate = now.AddDays(-40),
                PurchaseAmount = 249.00m,
                InvoiceNumber = "INV-APX-66120",
                CreatedAtUtc = watchCreated,
                SlaDeadlineUtc = watchCreated.AddHours(72),
                StatusHistory =
                {
                    new ComplaintStatusHistory { FromStatus = null, ToStatus = ComplaintStatus.Submitted, ChangedByUserId = consumer1User.Id, ActorName = consumer1.FullName, ActorRole = UserRoles.Consumer, Comments = "Submitted complaint.", ChangedAtUtc = watchCreated },
                    new ComplaintStatusHistory { FromStatus = ComplaintStatus.Submitted, ToStatus = ComplaintStatus.AdditionalInformationRequired, ChangedByUserId = repApexUser.Id, ActorName = repApexUser.FullName, ActorRole = UserRoles.CompanyRepresentative, Comments = "Please upload a photo or video of the firmware version screen.", ChangedAtUtc = watchCreated.AddHours(4) }
                },
                Messages =
                {
                    new ComplaintMessage { SenderUserId = repApexUser.Id, SenderName = repApexUser.FullName, SenderRole = UserRoles.CompanyRepresentative, MessageText = "Could you please share your watch serial number and confirm if the flicker stops when Always-On Display is toggled off?", IsInternalNote = false }
                }
            });

            db.Complaints.AddRange(seedComplaints);
            await db.SaveChangesAsync();

            // Seed initial Notifications and Audit Log
            db.Notifications.AddRange(
                new Notification
                {
                    UserId = consumer1User.Id,
                    Title = "Additional Information Requested (CMP-2026-000204)",
                    Message = "Apex Electronics requested your watch serial number to proceed.",
                    Type = NotificationType.InfoRequested,
                    ActionUrl = $"/Complaints/Details/{seedComplaints.Last().Id}"
                },
                new Notification
                {
                    UserId = adminUser.Id,
                    Title = "Level 2 Critical Escalation Active",
                    Message = "FinSwift UPI complaint CMP-2026-000202 requires executive oversight.",
                    Type = NotificationType.ComplaintEscalated
                }
            );

            db.AuditLogs.Add(new AuditLog
            {
                UserId = adminUser.Id,
                UserEmail = adminUser.Email,
                UserRole = UserRoles.Admin,
                Action = "DatabaseSeeded",
                EntityType = "System",
                EntityId = "SeedV1",
                Details = "Initialized demonstration companies, SLA policies, categories, and sample complaints."
            });

            await db.SaveChangesAsync();
            logger.LogInformation("Database seeding completed with {Count} sample complaints.", seedComplaints.Count);
        }
    }

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string fullName,
        string password,
        string role)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = fullName,
                EmailConfirmed = true
            };
            var result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                var errors = string.Join("; ", result.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to seed user {email}: {errors}");
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
            await userManager.AddToRoleAsync(user, role);

        return user;
    }
}
