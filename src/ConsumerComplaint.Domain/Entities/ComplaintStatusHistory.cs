using ConsumerComplaint.Domain.Common;
using ConsumerComplaint.Domain.Enums;

namespace ConsumerComplaint.Domain.Entities;

public class ComplaintStatusHistory : BaseEntity
{
    public int ComplaintId { get; set; }
    public ComplaintStatus? FromStatus { get; set; }
    public ComplaintStatus ToStatus { get; set; }
    public string ChangedByUserId { get; set; } = string.Empty;
    public string ActorName { get; set; } = string.Empty;
    public string ActorRole { get; set; } = string.Empty;
    public string? Comments { get; set; }
    public DateTime ChangedAtUtc { get; set; } = DateTime.UtcNow;

    public Complaint Complaint { get; set; } = null!;
}
