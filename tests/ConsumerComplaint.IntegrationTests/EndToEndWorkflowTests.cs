using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ConsumerComplaint.Application.Common;
using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Application.Interfaces;
using ConsumerComplaint.Domain.Enums;
using ConsumerComplaint.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ConsumerComplaint.IntegrationTests;

public class EndToEndWorkflowTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };
    private readonly SqliteConnection _connection;
    private readonly WebApplicationFactory<Program> _factory;

    public EndToEndWorkflowTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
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
                services.RemoveAll(typeof(DbContextOptions<ApplicationDbContext>));
                services.RemoveAll(typeof(IDbContextOptionsConfiguration<ApplicationDbContext>));
                services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection));
                services.AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>();
            });
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Database.EnsureCreated();
        }
        DatabaseSeeder.SeedAsync(_factory.Services, runMigrations: false).GetAwaiter().GetResult();
    }

    [Fact]
    public async Task PublicPages_AndAnalyticsEndpoints_RenderWithSeededData()
    {
        using var client = _factory.CreateClient();

        var companiesPage = await client.GetAsync("/Home/Companies");
        var analyticsPage = await client.GetAsync("/Home/Analytics");
        var overviewApi = await client.GetAsync("/api/v1/analytics/overview");
        var health = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, companiesPage.StatusCode);
        Assert.Equal(HttpStatusCode.OK, analyticsPage.StatusCode);
        Assert.Equal(HttpStatusCode.OK, overviewApi.StatusCode);
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal("Healthy", await health.Content.ReadAsStringAsync());

        var body = await overviewApi.Content.ReadFromJsonAsync<ApiResponse<PublicAnalyticsOverviewDto>>(JsonOpts);
        Assert.NotNull(body);
        Assert.True(body.Success);
        Assert.True(body.Data!.TotalComplaints >= 5);
        Assert.True(body.Data.ContainsDemoSeedData);
    }

    [Fact]
    public async Task FullComplaintLifecycle_EnforcesRoles_HidesInternalNotes_AndRunsSlaEscalation()
    {
        using var client = _factory.CreateClient();

        // 1. Register a brand-new consumer via API
        var newEmail = $"qa_{Guid.NewGuid():N}@consumerportal.demo";
        var regResp = await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequestDto
        {
            FullName = "QA Integration Consumer",
            Email = newEmail,
            Password = "TestUser@123!",
            City = "Pune",
            State = "Maharashtra"
        });
        Assert.Equal(HttpStatusCode.Created, regResp.StatusCode);
        var regEnvelope = await regResp.Content.ReadFromJsonAsync<ApiResponse<AuthResponseDto>>(JsonOpts);
        var consumerToken = regEnvelope!.Data!.Token;

        // 2. Consumer cannot access Admin dashboard API (403 Forbidden)
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", consumerToken);
        var forbiddenResp = await client.GetAsync("/api/v1/admin/dashboard");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenResp.StatusCode);

        // 3. Fetch verified companies and products
        var compResp = await client.GetFromJsonAsync<ApiResponse<IReadOnlyList<CompanyPublicDto>>>("/api/v1/companies", JsonOpts);
        var apex = compResp!.Data!.First(c => c.Name.Contains("Apex"));
        var prodResp = await client.GetFromJsonAsync<ApiResponse<IReadOnlyList<ProductDto>>>($"/api/v1/companies/{apex.Id}/products", JsonOpts);
        var product = prodResp!.Data!.First();

        // 4. Submit complaint as Consumer
        var createResp = await client.PostAsJsonAsync("/api/v1/complaints", new CreateComplaintDto
        {
            CompanyId = apex.Id,
            ProductId = product.Id,
            CategoryId = product.CategoryId,
            Title = "Integration test laptop power adapter failure",
            Description = "Power adapter stopped delivering charge after 3 weeks of standard office use.",
            Priority = ComplaintPriority.High,
            PurchaseDate = DateTime.UtcNow.AddDays(-21),
            PurchaseAmount = 89.50m,
            InvoiceNumber = "INV-QA-1001"
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = (await createResp.Content.ReadFromJsonAsync<ApiResponse<ComplaintDetailDto>>(JsonOpts))!.Data!;
        Assert.Equal(ComplaintStatus.Submitted, created.Status);
        Assert.StartsWith("CMP-", created.ReferenceNumber);

        // 5. Public anonymous tracking works without leaking consumer email
        using var anonClient = _factory.CreateClient();
        var trackResp = await anonClient.GetAsync($"/api/v1/complaints/track/{created.ReferenceNumber}");
        Assert.Equal(HttpStatusCode.OK, trackResp.StatusCode);
        var trackText = await trackResp.Content.ReadAsStringAsync();
        Assert.DoesNotContain(newEmail, trackText);

        // 6. Company Rep logs in, acknowledges, posts BOTH public reply and INTERNAL note, then resolves
        var repLogin = await anonClient.PostAsJsonAsync("/api/v1/auth/login", new LoginRequestDto
        {
            Email = "rep.apex@consumerportal.demo",
            Password = "Company@Demo123!"
        });
        Assert.Equal(HttpStatusCode.OK, repLogin.StatusCode);
        var repToken = (await repLogin.Content.ReadFromJsonAsync<ApiResponse<AuthResponseDto>>(JsonOpts))!.Data!.Token;

        using var repClient = _factory.CreateClient();
        repClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", repToken);

        var ackResp = await repClient.PutAsJsonAsync($"/api/v1/complaints/{created.Id}", new UpdateComplaintStatusDto
        {
            NewStatus = ComplaintStatus.Acknowledged,
            Comments = "Assigned to Apex hardware diagnostics."
        });
        Assert.Equal(HttpStatusCode.OK, ackResp.StatusCode);

        var invResp = await repClient.PutAsJsonAsync($"/api/v1/complaints/{created.Id}", new UpdateComplaintStatusDto
        {
            NewStatus = ComplaintStatus.InvestigationInProgress,
            Comments = "Hardware bench testing started."
        });
        Assert.Equal(HttpStatusCode.OK, invResp.StatusCode);

        var internalMsgResp = await repClient.PostAsJsonAsync($"/api/v1/complaints/{created.Id}/messages", new AddComplaintMessageDto
        {
            MessageText = "CONFIDENTIAL_INTERNAL_SUPPLIER_BATCH_NOTE",
            IsInternalNote = true
        });
        Assert.Equal(HttpStatusCode.Created, internalMsgResp.StatusCode);

        var publicMsgResp = await repClient.PostAsJsonAsync($"/api/v1/complaints/{created.Id}/messages", new AddComplaintMessageDto
        {
            MessageText = "Replacement adapter approved for dispatch.",
            IsInternalNote = false
        });
        Assert.Equal(HttpStatusCode.Created, publicMsgResp.StatusCode);

        // 7. Consumer retrieves complaint and MUST NOT see internal note
        var consumerDetail = (await client.GetFromJsonAsync<ApiResponse<ComplaintDetailDto>>($"/api/v1/complaints/{created.Id}", JsonOpts))!.Data!;
        Assert.Single(consumerDetail.Messages);
        Assert.DoesNotContain(consumerDetail.Messages, m => m.IsInternalNote || m.MessageText.Contains("CONFIDENTIAL_INTERNAL_SUPPLIER_BATCH_NOTE"));

        // 8. Company Rep resolves complaint, Consumer submits feedback
        var resolveResp = await repClient.PostAsJsonAsync($"/api/v1/complaints/{created.Id}/resolve", new ResolveComplaintDto
        {
            ResolutionSummary = "Dispatched replacement 100W USB-C power adapter via courier.",
            MarkFinalResolved = true,
            RootCauseAnalysis = "Faulty capacitor on rectifier stage.",
            ActionPlan = "Replace unit under warranty."
        });
        Assert.Equal(HttpStatusCode.OK, resolveResp.StatusCode);

        var feedbackResp = await client.PostAsJsonAsync($"/api/v1/complaints/{created.Id}/feedback", new SubmitFeedbackDto
        {
            Rating = 5,
            ResponseSpeedRating = 5,
            Comments = "Fast resolution!",
            WouldRecommend = true
        });
        Assert.Equal(HttpStatusCode.Created, feedbackResp.StatusCode);

        // 9. Admin logs in and triggers SLA evaluation scan -> catches seeded overdue complaint
        var adminLogin = await anonClient.PostAsJsonAsync("/api/v1/auth/login", new LoginRequestDto
        {
            Email = "admin@consumerportal.demo",
            Password = "Admin@Demo123!"
        });
        Assert.Equal(HttpStatusCode.OK, adminLogin.StatusCode);
        var adminToken = (await adminLogin.Content.ReadFromJsonAsync<ApiResponse<AuthResponseDto>>(JsonOpts))!.Data!.Token;

        using var adminClient = _factory.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var slaScanResp = await adminClient.PostAsync("/api/v1/admin/sla-scan", null);
        Assert.Equal(HttpStatusCode.OK, slaScanResp.StatusCode);
        var slaResult = (await slaScanResp.Content.ReadFromJsonAsync<ApiResponse<SlaScanResult>>(JsonOpts))!.Data!;
        Assert.True(slaResult.EscalationsTriggered >= 1);
    }

    public void Dispose()
    {
        _factory.Dispose();
        _connection.Dispose();
    }
}
