using ConsumerComplaint.Domain.Common;
using ConsumerComplaint.Domain.Enums;

namespace ConsumerComplaint.Domain.Entities;

public class ComplaintCategory : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string IconCss { get; set; } = "bi-tag";
    public int? ParentCategoryId { get; set; }
    public ComplaintPriority DefaultPriority { get; set; } = ComplaintPriority.Medium;
    public bool IsMedTechCategory { get; set; }
    public bool IsActive { get; set; } = true;

    public ComplaintCategory? ParentCategory { get; set; }
    public ICollection<ComplaintCategory> Subcategories { get; set; } = new List<ComplaintCategory>();
    public ICollection<Product> Products { get; set; } = new List<Product>();
    public ICollection<Complaint> Complaints { get; set; } = new List<Complaint>();
    public ICollection<Complaint> SubcategoryComplaints { get; set; } = new List<Complaint>();
}
