using System.Net;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ConsumerComplaint.IntegrationTests;

public class PortalSmokeTests
{
    [Fact]
    public async Task PublicPortalPages_RenderWithoutDatabaseStartup()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var home = await client.GetAsync("/");
        var login = await client.GetAsync("/Account/Login");
        var register = await client.GetAsync("/Account/Register");
        var tracking = await client.GetAsync("/Complaints/Track");
        var about = await client.GetAsync("/Home/About");

        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        Assert.Equal(HttpStatusCode.OK, tracking.StatusCode);
        Assert.Equal(HttpStatusCode.OK, about.StatusCode);
        Assert.Contains("Your voice deserves a resolution", await home.Content.ReadAsStringAsync());
        Assert.Contains("Create your consumer account", await register.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AdminDashboard_RequiresAuthenticatedAdminRole()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var response = await client.GetAsync("/Admin");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/Login", response.Headers.Location?.AbsolutePath);
    }

    [Fact]
    public async Task SwaggerOpenApiDocument_IsAvailableInDevelopment()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var swagger = await client.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK, swagger.StatusCode);
        var json = await swagger.Content.ReadAsStringAsync();
        Assert.Contains("/api/v1/complaints", json);
        Assert.Contains("/api/v1/analytics/overview", json);
    }

    [Fact]
    public async Task ProductionEnvironment_HidesSwaggerAndDemoCredentials()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ENVIRONMENT", "Production");
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=localhost;Database=prod_check;Username=u;Password=p");
            builder.UseSetting("JwtSettings:SigningKey", "IntegrationTest_SigningKey_MustBeAtLeast32Chars!");
            builder.UseSetting("Database:SkipStartupMigrationAndSeed", "true");
            builder.UseSetting("SlaEngine:DisableHostedWorker", "true");
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>();
            });
        });

        using var client = factory.CreateClient();
        var swagger = await client.GetAsync("/swagger/v1/swagger.json");
        var login = await client.GetAsync("/Account/Login");

        Assert.Equal(HttpStatusCode.NotFound, swagger.StatusCode);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var loginHtml = await login.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Seeded Demo Accounts", loginHtml);
        Assert.DoesNotContain("Admin@Demo123!", loginHtml);
    }

    private static WebApplicationFactory<Program> CreateFactory()
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Database:SkipStartupMigrationAndSeed"] = "true",
                    ["SlaEngine:DisableHostedWorker"] = "true",
                    ["JwtSettings:SigningKey"] = "IntegrationTest_SigningKey_MustBeAtLeast32Chars!"
                });
            });
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>();
            });
        });
    }
}
