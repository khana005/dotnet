using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Application.Interfaces;
using ConsumerComplaint.Domain.Entities;
using ConsumerComplaint.Domain.Enums;
using ConsumerComplaint.Domain.Exceptions;
using ConsumerComplaint.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ConsumerComplaint.Infrastructure.Services;

public class ProductReviewService : IProductReviewService
{
    private readonly ApplicationDbContext _db;
    private readonly IAuditService _audit;

    public ProductReviewService(ApplicationDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<IReadOnlyList<ProductReviewDto>> GetProductReviewsAsync(int productId, CancellationToken ct = default)
    {
        if (!await _db.Products.AnyAsync(product => product.Id == productId && product.IsActive, ct))
            throw new NotFoundException("Product", productId);

        return await _db.ProductReviews
            .AsNoTracking()
            .Where(review => review.ProductId == productId)
            .OrderByDescending(review => review.CreatedAtUtc)
            .Select(review => new ProductReviewDto
            {
                Id = review.Id,
                ProductId = review.ProductId,
                Rating = review.Rating,
                Title = review.Title,
                ReviewText = review.ReviewText,
                WouldRecommend = review.WouldRecommend,
                CreatedAtUtc = review.CreatedAtUtc
            })
            .ToListAsync(ct);
    }

    public async Task<ProductReviewDto?> GetConsumerProductReviewAsync(int productId, string consumerUserId, CancellationToken ct = default)
    {
        var consumer = await _db.ConsumerProfiles.AsNoTracking()
            .FirstOrDefaultAsync(profile => profile.UserId == consumerUserId, ct);
        if (consumer is null)
            return null;

        return await _db.ProductReviews
            .AsNoTracking()
            .Where(review => review.ProductId == productId && review.ConsumerId == consumer.Id)
            .Select(review => new ProductReviewDto
            {
                Id = review.Id,
                ProductId = review.ProductId,
                Rating = review.Rating,
                Title = review.Title,
                ReviewText = review.ReviewText,
                WouldRecommend = review.WouldRecommend,
                CreatedAtUtc = review.CreatedAtUtc
            })
            .FirstOrDefaultAsync(ct);
    }

    public async Task<ProductReviewDto> SubmitProductReviewAsync(
        int productId,
        string consumerUserId,
        SubmitProductReviewDto dto,
        CancellationToken ct = default)
    {
        var title = dto.Title.Trim();
        var reviewText = dto.ReviewText.Trim();
        if (dto.Rating is < 1 or > 5)
            throw new DomainException("Product ratings must be between 1 and 5.");
        if (title.Length is < 3 or > 150)
            throw new DomainException("Review titles must be between 3 and 150 characters.");
        if (reviewText.Length is < 10 or > 2000)
            throw new DomainException("Product reviews must be between 10 and 2,000 characters.");

        var consumer = await _db.ConsumerProfiles
            .FirstOrDefaultAsync(profile => profile.UserId == consumerUserId, ct)
            ?? throw new NotFoundException("ConsumerProfile", consumerUserId);

        var complaint = await _db.Complaints
            .FirstOrDefaultAsync(item =>
                item.Id == dto.ComplaintId &&
                item.ProductId == productId &&
                item.ConsumerId == consumer.Id, ct)
            ?? throw new UnauthorizedDomainException("A product review must be tied to your own complaint for this product.");

        if (complaint.Status is not (ComplaintStatus.ResolutionProposed or ComplaintStatus.Resolved or ComplaintStatus.Closed))
            throw new DomainException("You can review this product after a resolution has been proposed.");

        if (await _db.ProductReviews.AnyAsync(review => review.ProductId == productId && review.ConsumerId == consumer.Id, ct))
            throw new DomainException("You have already reviewed this product.");

        var product = await _db.Products.FirstOrDefaultAsync(item => item.Id == productId && item.IsActive, ct)
            ?? throw new NotFoundException("Product", productId);

        var review = new ProductReview
        {
            ProductId = product.Id,
            ConsumerId = consumer.Id,
            ComplaintId = complaint.Id,
            Rating = dto.Rating,
            Title = title,
            ReviewText = reviewText,
            WouldRecommend = dto.WouldRecommend
        };

        _db.ProductReviews.Add(review);
        await _db.SaveChangesAsync(ct);

        var userEmail = await _db.Users.AsNoTracking()
            .Where(user => user.Id == consumerUserId)
            .Select(user => user.Email)
            .FirstOrDefaultAsync(ct);
        await _audit.LogAsync(
            consumerUserId,
            userEmail,
            UserRoles.Consumer,
            "ProductReviewSubmitted",
            nameof(ProductReview),
            review.Id.ToString(),
            $"Consumer reviewed product {product.Name} after complaint {complaint.ReferenceNumber}.",
            ct: ct);

        return ToDto(review);
    }

    private static ProductReviewDto ToDto(ProductReview review) => new()
    {
        Id = review.Id,
        ProductId = review.ProductId,
        Rating = review.Rating,
        Title = review.Title,
        ReviewText = review.ReviewText,
        WouldRecommend = review.WouldRecommend,
        CreatedAtUtc = review.CreatedAtUtc
    };
}
