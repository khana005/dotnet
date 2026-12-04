using System.ComponentModel.DataAnnotations;
using ConsumerComplaint.Domain.Enums;

namespace ConsumerComplaint.Application.DTOs;

public class CreateComplaintDto
{
    [Required]
    public int CompanyId { get; set; }

    [Required]
    public int ProductId { get; set; }

    [Required]
    public int CategoryId { get; set; }

    public int? SubcategoryId { get; set; }

    [Required, StringLength(180, MinimumLength = 6)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(4000, MinimumLength = 20)]
    public string Description { get; set; } = string.Empty;

    [Required]
    public ComplaintPriority Priority { get; set; } = ComplaintPriority.Medium;

    [Required]
    public DateTime PurchaseDate { get; set; } = DateTime.UtcNow.Date;

    [Range(0, 100000000)]
    public decimal? PurchaseAmount { get; set; }

    [StringLength(80)]
    public string? InvoiceNumber { get; set; }

    // Optional MedTech quality monitoring fields
    [StringLength(120)]
    public string? DeviceModel { get; set; }

    [StringLength(80)]
    public string? BatchLotNumber { get; set; }

    [StringLength(150)]
    public string? ManufacturerName { get; set; }

    public IncidentSeverity IncidentSeverity { get; set; } = IncidentSeverity.None;
}

public class UpdateComplaintStatusDto
{
    [Required]
    public ComplaintStatus NewStatus { get; set; }

    [StringLength(1500)]
    public string? Comments { get; set; }

    [StringLength(2000)]
    public string? ResolutionSummary { get; set; }
}

public class ResolveComplaintDto
{
    [Required, StringLength(2000, MinimumLength = 10)]
    public string ResolutionSummary { get; set; } = string.Empty;

    public bool MarkFinalResolved { get; set; } = true;

    [StringLength(1000)]
    public string? RootCauseAnalysis { get; set; }

    [StringLength(1500)]
    public string? ActionPlan { get; set; }

    [StringLength(1000)]
    public string? PreventiveMeasures { get; set; }
}

public class EscalateComplaintDto
{
    [Required, StringLength(1000, MinimumLength = 10)]
    public string Reason { get; set; } = string.Empty;
}

public class ReopenComplaintDto
{
    [Required, StringLength(1000, MinimumLength = 10)]
    public string Reason { get; set; } = string.Empty;
}

public class AddComplaintMessageDto
{
    [Required, StringLength(2000, MinimumLength = 2)]
    public string MessageText { get; set; } = string.Empty;

    public bool IsInternalNote { get; set; }
}

public class SubmitFeedbackDto
{
    [Range(1, 5)]
    public int Rating { get; set; }

    [Range(1, 5)]
    public int ResponseSpeedRating { get; set; }

    [StringLength(1500)]
    public string? Comments { get; set; }

    public bool WouldRecommend { get; set; } = true;
}

public class ComplaintFilterDto
{
    public string? Search { get; set; }
    public ComplaintStatus? Status { get; set; }
    public ComplaintPriority? Priority { get; set; }
    public int? CategoryId { get; set; }
    public int? CompanyId { get; set; }
    public bool? OverdueOnly { get; set; }
    public bool? EscalatedOnly { get; set; }
    public DateTime? FromDateUtc { get; set; }
    public DateTime? ToDateUtc { get; set; }
    public string SortBy { get; set; } = "CreatedAtUtc";
    public bool SortDescending { get; set; } = true;
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 12;
}

public class ComplaintSummaryDto
{
    public int Id { get; set; }
    public string ReferenceNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ConsumerName { get; set; } = string.Empty;
    public int CompanyId { get; set; }
    public string CompanyName { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public ComplaintPriority Priority { get; set; }
    public ComplaintStatus Status { get; set; }
    public EscalationLevel EscalationLevel { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime SlaDeadlineUtc { get; set; }
    public bool IsOverdue => !ComplaintStatusExtensions.IsClosedOrResolved(Status) && SlaDeadlineUtc < DateTime.UtcNow;
    public string? AssignedRepresentativeName { get; set; }
}

public static class ComplaintStatusExtensions
{
    public static bool IsClosedOrResolved(ComplaintStatus status)
        => status is ComplaintStatus.Resolved or ComplaintStatus.Closed or ComplaintStatus.Rejected;
}

public class ComplaintDetailDto
{
    public int Id { get; set; }
    public string ReferenceNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int ConsumerId { get; set; }
    public string ConsumerName { get; set; } = string.Empty;
    public string ConsumerEmail { get; set; } = string.Empty;
    public int CompanyId { get; set; }
    public string CompanyName { get; set; } = string.Empty;
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string ProductSku { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public bool IsMedTechCategory { get; set; }
    public string? SubcategoryName { get; set; }
    public ComplaintPriority Priority { get; set; }
    public ComplaintStatus Status { get; set; }
    public EscalationLevel EscalationLevel { get; set; }
    public DateTime PurchaseDate { get; set; }
    public decimal? PurchaseAmount { get; set; }
    public string? InvoiceNumber { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public DateTime SlaDeadlineUtc { get; set; }
    public bool SlaWarningSent { get; set; }
    public bool IsOverdue => !ComplaintStatusExtensions.IsClosedOrResolved(Status) && SlaDeadlineUtc < DateTime.UtcNow;
    public string? AssignedRepresentativeName { get; set; }
    public string? AssignedAdminUserId { get; set; }
    public string? ResolutionSummary { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public int ReopenCount { get; set; }

    // MedTech fields
    public string? DeviceModel { get; set; }
    public string? BatchLotNumber { get; set; }
    public string? ManufacturerName { get; set; }
    public IncidentSeverity IncidentSeverity { get; set; }

    public int? PossibleDuplicateOfId { get; set; }
    public string? PossibleDuplicateReference { get; set; }

    public IReadOnlyList<ComplaintAttachmentDto> Attachments { get; set; } = Array.Empty<ComplaintAttachmentDto>();
    public IReadOnlyList<ComplaintMessageDto> Messages { get; set; } = Array.Empty<ComplaintMessageDto>();
    public IReadOnlyList<ComplaintStatusHistoryDto> Timeline { get; set; } = Array.Empty<ComplaintStatusHistoryDto>();
    public IReadOnlyList<EscalationHistoryDto> Escalations { get; set; } = Array.Empty<EscalationHistoryDto>();
    public IReadOnlyList<CorrectiveActionDto> CorrectiveActions { get; set; } = Array.Empty<CorrectiveActionDto>();
    public ComplaintFeedbackDto? Feedback { get; set; }
    public IReadOnlyList<ComplaintStatus> AllowedNextStatuses { get; set; } = Array.Empty<ComplaintStatus>();
}

public class PublicComplaintTrackingDto
{
    public string ReferenceNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string CompanyName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public ComplaintPriority Priority { get; set; }
    public ComplaintStatus Status { get; set; }
    public EscalationLevel EscalationLevel { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime SlaDeadlineUtc { get; set; }
    public bool IsOverdue => !ComplaintStatusExtensions.IsClosedOrResolved(Status) && SlaDeadlineUtc < DateTime.UtcNow;
    public DateTime? ResolvedAtUtc { get; set; }
    public IReadOnlyList<ComplaintStatusHistoryDto> Timeline { get; set; } = Array.Empty<ComplaintStatusHistoryDto>();
}

public class ComplaintAttachmentDto
{
    public int Id { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public AttachmentType AttachmentType { get; set; }
    public bool IsInternalOnly { get; set; }
    public string UploadedByName { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
}

public class ComplaintMessageDto
{
    public int Id { get; set; }
    public string SenderName { get; set; } = string.Empty;
    public string SenderRole { get; set; } = string.Empty;
    public string MessageText { get; set; } = string.Empty;
    public bool IsInternalNote { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class ComplaintStatusHistoryDto
{
    public ComplaintStatus? FromStatus { get; set; }
    public ComplaintStatus ToStatus { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string ActorRole { get; set; } = string.Empty;
    public string? Comments { get; set; }
    public DateTime ChangedAtUtc { get; set; }
}

public class EscalationHistoryDto
{
    public EscalationLevel FromLevel { get; set; }
    public EscalationLevel ToLevel { get; set; }
    public string Reason { get; set; } = string.Empty;
    public bool IsAutomatic { get; set; }
    public string NotifiedRoles { get; set; } = string.Empty;
    public DateTime EscalatedAtUtc { get; set; }
}

public class CorrectiveActionDto
{
    public int Id { get; set; }
    public string RecordedByName { get; set; } = string.Empty;
    public string RootCauseAnalysis { get; set; } = string.Empty;
    public string ActionPlan { get; set; } = string.Empty;
    public string? PreventiveMeasures { get; set; }
    public DateTime? TargetCompletionUtc { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class ComplaintFeedbackDto
{
    public int Rating { get; set; }
    public int ResponseSpeedRating { get; set; }
    public string? Comments { get; set; }
    public bool WouldRecommend { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
