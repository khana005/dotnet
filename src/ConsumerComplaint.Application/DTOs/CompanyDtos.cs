using System.ComponentModel.DataAnnotations;

namespace ConsumerComplaint.Application.DTOs;

public class CompanyPublicDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string RegistrationNumber { get; set; } = string.Empty;
    public string Industry { get; set; } = string.Empty;
    public string SupportEmail { get; set; } = string.Empty;
    public string? WebsiteUrl { get; set; }
    public string? HeadquartersCity { get; set; }
    public string? Description { get; set; }
    public bool IsVerified { get; set; }
    public int TotalComplaints { get; set; }
    public int ResolvedComplaints { get; set; }
    public double ResolutionRatePercent { get; set; }
    public double SlaCompliancePercent { get; set; }
    public double AverageRating { get; set; }
}

public class ProductDto
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public string CompanyName { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string SkuOrModel { get; set; } = string.Empty;
    public bool IsMedicalDevice { get; set; }
    public string? ManufacturerName { get; set; }
}

public class ProductReviewDto
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public int Rating { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ReviewText { get; set; } = string.Empty;
    public bool WouldRecommend { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class SubmitProductReviewDto
{
    [Range(1, int.MaxValue)]
    public int ComplaintId { get; set; }

    [Range(1, 5)]
    public int Rating { get; set; }

    [Required, StringLength(150, MinimumLength = 3)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(2000, MinimumLength = 10)]
    public string ReviewText { get; set; } = string.Empty;

    public bool WouldRecommend { get; set; } = true;
}

public class CategoryDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string IconCss { get; set; } = "bi-tag";
    public int? ParentCategoryId { get; set; }
    public string? ParentCategoryName { get; set; }
    public bool IsMedTechCategory { get; set; }
    public bool IsActive { get; set; }
    public int ComplaintCount { get; set; }
}

public class CompanyDashboardDto
{
    public int CompanyId { get; set; }
    public string CompanyName { get; set; } = string.Empty;
    public bool IsVerified { get; set; }
    public int TotalAssigned { get; set; }
    public int OpenComplaints { get; set; }
    public int OverdueComplaints { get; set; }
    public int EscalatedComplaints { get; set; }
    public int ResolvedComplaints { get; set; }
    public double SlaCompliancePercent { get; set; }
    public double AverageResolutionHours { get; set; }
    public double AverageFeedbackRating { get; set; }
    public IReadOnlyList<ComplaintSummaryDto> RecentComplaints { get; set; } = Array.Empty<ComplaintSummaryDto>();
}
