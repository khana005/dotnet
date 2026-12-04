using ConsumerComplaint.Domain.Common;

namespace ConsumerComplaint.Domain.Entities;

public class CompanyRepresentative : BaseEntity
{
    public string UserId { get; set; } = string.Empty;
    public int CompanyId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string JobTitle { get; set; } = "Customer Resolution Specialist";
    public string Department { get; set; } = "Consumer Affairs";
    public bool IsLeadRepresentative { get; set; }
    public bool IsActive { get; set; } = true;

    public Company Company { get; set; } = null!;
    public ICollection<Complaint> AssignedComplaints { get; set; } = new List<Complaint>();
    public ICollection<CorrectiveAction> RecordedCorrectiveActions { get; set; } = new List<CorrectiveAction>();
}
