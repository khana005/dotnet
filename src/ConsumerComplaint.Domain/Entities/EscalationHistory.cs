using ConsumerComplaint.Domain.Common;
using ConsumerComplaint.Domain.Enums;

namespace ConsumerComplaint.Domain.Entities;

public class EscalationHistory : BaseEntity
{
    public int ComplaintId { get; set; }
    public EscalationLevel FromLevel { get; set; }
    public EscalationLevel ToLevel { get; set; }
    public string Reason { get; set; } = string.Empty;
    public bool IsAutomatic { get; set; }
    public string? TriggeredByUserId { get; set; }
    public string NotifiedRoles { get; set; } = string.Empty;
    public DateTime EscalatedAtUtc { get; set; } = DateTime.UtcNow;

    public Complaint Complaint { get; set; } = null!;
}
