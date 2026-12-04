using ConsumerComplaint.Domain.Common;

namespace ConsumerComplaint.Domain.Entities;

public class Company : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string RegistrationNumber { get; set; } = string.Empty;
    public string Industry { get; set; } = string.Empty;
    public string SupportEmail { get; set; } = string.Empty;
    public string? SupportPhone { get; set; }
    public string? WebsiteUrl { get; set; }
    public string? Description { get; set; }
    public string? HeadquartersCity { get; set; }
    public bool IsVerified { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? VerifiedAtUtc { get; set; }

    public ICollection<CompanyRepresentative> Representatives { get; set; } = new List<CompanyRepresentative>();
    public ICollection<Product> Products { get; set; } = new List<Product>();
    public ICollection<Complaint> Complaints { get; set; } = new List<Complaint>();
}
