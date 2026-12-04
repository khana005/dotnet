using ConsumerComplaint.Domain.Common;
using ConsumerComplaint.Domain.Enums;

namespace ConsumerComplaint.Domain.Entities;

public class Complaint : BaseEntity
{
    public string ReferenceNumber { get; set; } = string.Empty;
    public int ConsumerId { get; set; }
    public int CompanyId { get; set; }
    public int ProductId { get; set; }
    public int CategoryId { get; set; }
    public int? SubcategoryId { get; set; }
    public int? AssignedRepresentativeId { get; set; }
    public string? AssignedAdminUserId { get; set; }

    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public ComplaintPriority Priority { get; set; } = ComplaintPriority.Medium;
    public ComplaintStatus Status { get; set; } = ComplaintStatus.Submitted;

    public DateTime PurchaseDate { get; set; }
    public decimal? PurchaseAmount { get; set; }
    public string? InvoiceNumber { get; set; }

    // SLA and Escalation fields (UTC)
    public DateTime SlaDeadlineUtc { get; set; }
    public bool SlaWarningSent { get; set; }
    public EscalationLevel EscalationLevel { get; set; } = EscalationLevel.None;
    public DateTime? LastEscalatedAtUtc { get; set; }
    public int SlaEvaluationFailureCount { get; set; }

    // Resolution and Closure fields
    public string? ResolutionSummary { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public int ReopenCount { get; set; }

    // Optional MedTech Medical-Device Quality Monitoring fields
    public string? DeviceModel { get; set; }
    public string? BatchLotNumber { get; set; }
    public string? ManufacturerName { get; set; }
    public IncidentSeverity IncidentSeverity { get; set; } = IncidentSeverity.None;

    // Duplicate Detection
    public int? PossibleDuplicateOfId { get; set; }
    public Complaint? PossibleDuplicateOf { get; set; }

    // Navigation properties
    public ConsumerProfile Consumer { get; set; } = null!;
    public Company Company { get; set; } = null!;
    public Product Product { get; set; } = null!;
    public ComplaintCategory Category { get; set; } = null!;
    public ComplaintCategory? Subcategory { get; set; }
    public CompanyRepresentative? AssignedRepresentative { get; set; }

    public ICollection<ComplaintAttachment> Attachments { get; set; } = new List<ComplaintAttachment>();
    public ICollection<ComplaintMessage> Messages { get; set; } = new List<ComplaintMessage>();
    public ICollection<ComplaintStatusHistory> StatusHistory { get; set; } = new List<ComplaintStatusHistory>();
    public ICollection<EscalationHistory> Escalations { get; set; } = new List<EscalationHistory>();
    public ICollection<CorrectiveAction> CorrectiveActions { get; set; } = new List<CorrectiveAction>();
    public ComplaintFeedback? Feedback { get; set; }
}
