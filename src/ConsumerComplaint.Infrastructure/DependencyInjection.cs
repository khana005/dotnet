using ConsumerComplaint.Application.Interfaces;
using ConsumerComplaint.Infrastructure.Identity;
using ConsumerComplaint.Infrastructure.Persistence;
using ConsumerComplaint.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ConsumerComplaint.Infrastructure;

public static class DependencyInjection
{
    public const string PostgresMigrationsAssembly = "ConsumerComplaint.PostgresMigrations";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration, bool registerHostedSlaWorker = true)
    {
        var (provider, connectionString) = DatabaseConnectionHelper.Resolve(configuration);

        services.AddDbContext<ApplicationDbContext>(options =>
        {
            if (provider == DatabaseProviderType.PostgreSql)
            {
                options.UseNpgsql(connectionString, npgsql =>
                {
                    npgsql.MigrationsAssembly(PostgresMigrationsAssembly);
                    npgsql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorCodesToAdd: null);
                });
            }
            else if (provider == DatabaseProviderType.Sqlite)
            {
                Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), "App_Data"));
                options.UseSqlite(connectionString);
            }
            else
            {
                options.UseSqlServer(connectionString, sql =>
                {
                    sql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName);
                    sql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorNumbersToAdd: null);
                });
            }
        });

        services.AddIdentity<ApplicationUser, IdentityRole>(options =>
        {
            options.Password.RequiredLength = 8;
            options.Password.RequireDigit = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireNonAlphanumeric = true;
            options.User.RequireUniqueEmail = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        })
        .AddEntityFrameworkStores<ApplicationDbContext>()
        .AddDefaultTokenProviders();

        services.AddSingleton<ISlaMonitorState, SlaMonitorState>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IFileStorageService, LocalSecureFileStorageService>();
        services.AddScoped<IQrCodeService, QrCodeService>();
        services.AddScoped<IPdfReportService, PdfReportService>();
        services.AddScoped<IExportService, ExportService>();

        services.AddScoped<IComplaintService, ComplaintService>();
        services.AddScoped<IProductReviewService, ProductReviewService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ICompanyService, CompanyService>();
        services.AddScoped<IAnalyticsService, AnalyticsService>();
        services.AddScoped<IAdminService, AdminService>();
        services.AddScoped<ISlaEvaluationService, SlaEvaluationService>();

        if (registerHostedSlaWorker)
        {
            services.AddHostedService<SlaEscalationBackgroundService>();
        }

        return services;
    }
}
