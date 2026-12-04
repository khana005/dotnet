using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Application.Interfaces;
using ConsumerComplaint.Domain.Entities;
using ConsumerComplaint.Domain.Enums;
using ConsumerComplaint.Domain.Exceptions;
using ConsumerComplaint.Infrastructure.Identity;
using ConsumerComplaint.Infrastructure.Persistence;
using ConsumerComplaint.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace ConsumerComplaint.UnitTests;

public class ProductReviewServiceTests
{
    [Fact]
    public async Task SubmitProductReviewAsync_AllowsOneReviewForAnOwnedResolvedComplaint()
    {
        await using var db = await CreateDatabaseAsync(ComplaintStatus.Resolved, consumerId: 1);
        var service = new ProductReviewService(db, new NoopAuditService());
        var dto = new SubmitProductReviewDto
        {
            ComplaintId = 12,
            Rating = 5,
            Title = "Works as expected",
            ReviewText = "The replacement resolved my product issue.",
            WouldRecommend = true
        };

        var review = await service.SubmitProductReviewAsync(7, "consumer-1", dto);
        var duplicate = await Assert.ThrowsAsync<DomainException>(
            () => service.SubmitProductReviewAsync(7, "consumer-1", dto));

        Assert.Equal(5, review.Rating);
        Assert.Contains("already reviewed", duplicate.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SubmitProductReviewAsync_RejectsComplaintOwnedByAnotherConsumer()
    {
        await using var db = await CreateDatabaseAsync(ComplaintStatus.Resolved, consumerId: 2);
        var service = new ProductReviewService(db, new NoopAuditService());
        var dto = new SubmitProductReviewDto
        {
            ComplaintId = 12,
            Rating = 4,
            Title = "Good product",
            ReviewText = "This review should not be accepted."
        };

        await Assert.ThrowsAsync<UnauthorizedDomainException>(
            () => service.SubmitProductReviewAsync(7, "consumer-1", dto));
    }

    [Fact]
    public async Task SubmitProductReviewAsync_RequiresResolutionToBeProposed()
    {
        await using var db = await CreateDatabaseAsync(ComplaintStatus.UnderReview, consumerId: 1);
        var service = new ProductReviewService(db, new NoopAuditService());
        var dto = new SubmitProductReviewDto
        {
            ComplaintId = 12,
            Rating = 4,
            Title = "Product feedback",
            ReviewText = "This is too early to be accepted."
        };

        await Assert.ThrowsAsync<DomainException>(
            () => service.SubmitProductReviewAsync(7, "consumer-1", dto));
    }

    [Fact]
    public async Task SubmitProductReviewAsync_RejectsRatingsOutsideTheAllowedRange()
    {
        await using var db = await CreateDatabaseAsync(ComplaintStatus.Resolved, consumerId: 1);
        var service = new ProductReviewService(db, new NoopAuditService());
        var dto = new SubmitProductReviewDto
        {
            ComplaintId = 12,
            Rating = 6,
            Title = "Product feedback",
            ReviewText = "This rating should be rejected."
        };

        await Assert.ThrowsAsync<DomainException>(
            () => service.SubmitProductReviewAsync(7, "consumer-1", dto));
    }

    private static async Task<ApplicationDbContext> CreateDatabaseAsync(ComplaintStatus status, int consumerId)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new ApplicationDbContext(options);

        var user1 = new ApplicationUser { Id = "consumer-1", UserName = "consumer-1", Email = "one@example.test" };
        var user2 = new ApplicationUser { Id = "consumer-2", UserName = "consumer-2", Email = "two@example.test" };
        var consumer1 = new ConsumerProfile { Id = 1, UserId = user1.Id, FullName = "Consumer One", Email = user1.Email };
        var consumer2 = new ConsumerProfile { Id = 2, UserId = user2.Id, FullName = "Consumer Two", Email = user2.Email };
        var company = new Company
        {
            Id = 3,
            Name = "Example Company",
            RegistrationNumber = "EXAMPLE-001",
            Industry = "Consumer Goods",
            SupportEmail = "support@example.test"
        };
        var category = new ComplaintCategory { Id = 4, Name = "Products" };
        var product = new Product
        {
            Id = 7,
            CompanyId = company.Id,
            CategoryId = category.Id,
            Name = "Example Product",
            SkuOrModel = "SKU-7",
            Company = company,
            Category = category
        };
        var complaint = new Complaint
        {
            Id = 12,
            ReferenceNumber = "CMP-2026-000012",
            ConsumerId = consumerId,
            CompanyId = company.Id,
            ProductId = product.Id,
            CategoryId = category.Id,
            Title = "Product issue",
            Description = "A sufficiently long complaint description.",
            Status = status,
            SlaDeadlineUtc = DateTime.UtcNow.AddDays(1),
            Consumer = consumerId == 1 ? consumer1 : consumer2,
            Company = company,
            Product = product,
            Category = category
        };

        db.Users.AddRange(user1, user2);
        db.ConsumerProfiles.AddRange(consumer1, consumer2);
        db.Companies.Add(company);
        db.ComplaintCategories.Add(category);
        db.Products.Add(product);
        db.Complaints.Add(complaint);
        await db.SaveChangesAsync();
        return db;
    }

    private sealed class NoopAuditService : IAuditService
    {
        public Task LogAsync(
            string? userId,
            string? userEmail,
            string? userRole,
            string action,
            string entityType,
            string entityId,
            string? details = null,
            string? ipAddress = null,
            string? correlationId = null,
            CancellationToken ct = default) => Task.CompletedTask;
    }
}
