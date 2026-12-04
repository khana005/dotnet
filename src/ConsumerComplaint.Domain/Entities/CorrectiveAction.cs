using ConsumerComplaint.Domain.Common;

namespace ConsumerComplaint.Domain.Entities;

public class CorrectiveAction : BaseEntity
{
    public int ComplaintId { get; set; }
    public int RecordedByRepresentativeId { get; set; }
    public string RootCauseAnalysis { get; set; } = string.Empty;
    public string ActionPlan { get; set; } = string.Empty;
    public string? PreventiveMeasures { get; set; }
    public DateTime? TargetCompletionUtc { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime? CompletedAtUtc { get; set; }

    public Complaint Complaint { get; set; } = null!;
    public CompanyRepresentative RecordedByRepresentative { get; set; } = null!;
}
