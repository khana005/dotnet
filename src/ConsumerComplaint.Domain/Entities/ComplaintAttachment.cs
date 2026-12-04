using ConsumerComplaint.Domain.Common;
using ConsumerComplaint.Domain.Enums;

namespace ConsumerComplaint.Domain.Entities;

public class ComplaintAttachment : BaseEntity
{
    public int ComplaintId { get; set; }
    public string UploadedByUserId { get; set; } = string.Empty;
    public string UploadedByName { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public AttachmentType AttachmentType { get; set; } = AttachmentType.Evidence;
    public bool IsInternalOnly { get; set; }

    public Complaint Complaint { get; set; } = null!;
}
