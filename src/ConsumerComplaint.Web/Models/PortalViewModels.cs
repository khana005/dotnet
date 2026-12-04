using System.ComponentModel.DataAnnotations;
using ConsumerComplaint.Application.Common;
using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ConsumerComplaint.Web.Models;

public class ComplaintCreateViewModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Select a company.")]
    public int CompanyId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Select a product.")]
    public int ProductId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Select a category.")]
    public int CategoryId { get; set; }

    public int? SubcategoryId { get; set; }

    [Required, StringLength(180, MinimumLength = 6)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(4000, MinimumLength = 20)]
    public string Description { get; set; } = string.Empty;

    public ComplaintPriority Priority { get; set; } = ComplaintPriority.Medium;

    [DataType(DataType.Date)]
    public DateTime PurchaseDate { get; set; } = DateTime.Today;

    [Range(0, 100000000)]
    public decimal? PurchaseAmount { get; set; }

    [StringLength(80)]
    public string? InvoiceNumber { get; set; }

    [StringLength(120)]
    public string? DeviceModel { get; set; }

    [StringLength(80)]
    public string? BatchLotNumber { get; set; }

    [StringLength(150)]
    public string? ManufacturerName { get; set; }

    public IncidentSeverity IncidentSeverity { get; set; }
    public List<IFormFile> Attachments { get; set; } = [];
    public IReadOnlyList<CompanyPublicDto> Companies { get; set; } = [];
    public IReadOnlyList<CategoryDto> Categories { get; set; } = [];
}

public class ComplaintTrackViewModel
{
    [Required, StringLength(40)]
    public string ReferenceNumber { get; set; } = string.Empty;

    public PublicComplaintTrackingDto? Complaint { get; set; }
    public bool Searched { get; set; }
}

public class ProfileEditViewModel : UpdateConsumerProfileDto
{
    public string Email { get; set; } = string.Empty;
}

public class ProductReviewsViewModel
{
    public int ProductId { get; set; }
    public int? ComplaintId { get; set; }
    public IReadOnlyList<ProductReviewDto> Reviews { get; set; } = [];
    public ProductReviewDto? ConsumerReview { get; set; }
    public double AverageRating => Reviews.Count == 0 ? 0 : Math.Round(Reviews.Average(review => review.Rating), 1);
}

public class CompanyDashboardViewModel
{
    public CompanyDashboardDto Dashboard { get; set; } = new();
    public PagedResult<ComplaintSummaryDto> Complaints { get; set; } = new();
}

public class AdminDashboardViewModel
{
    public AdminDashboardDto Dashboard { get; set; } = new();
    public PagedResult<ComplaintSummaryDto> Complaints { get; set; } = new();
}
