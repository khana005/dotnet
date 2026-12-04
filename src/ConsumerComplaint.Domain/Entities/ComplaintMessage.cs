using ConsumerComplaint.Domain.Common;

namespace ConsumerComplaint.Domain.Entities;

public class ComplaintMessage : BaseEntity
{
    public int ComplaintId { get; set; }
    public string SenderUserId { get; set; } = string.Empty;
    public string SenderName { get; set; } = string.Empty;
    public string SenderRole { get; set; } = string.Empty;
    public string MessageText { get; set; } = string.Empty;
    public bool IsInternalNote { get; set; }

    public Complaint Complaint { get; set; } = null!;
}
