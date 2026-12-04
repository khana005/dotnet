using ConsumerComplaint.Domain.Common;

namespace ConsumerComplaint.Domain.Entities;

public class Product : BaseEntity
{
    public int CompanyId { get; set; }
    public int CategoryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string SkuOrModel { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsMedicalDevice { get; set; }
    public string? ManufacturerName { get; set; }
    public bool IsActive { get; set; } = true;

    public Company Company { get; set; } = null!;
    public ComplaintCategory Category { get; set; } = null!;
    public ICollection<Complaint> Complaints { get; set; } = new List<Complaint>();
    public ICollection<ProductReview> Reviews { get; set; } = new List<ProductReview>();
}
