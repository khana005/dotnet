using ConsumerComplaint.Domain.Common;
using ConsumerComplaint.Domain.Enums;

namespace ConsumerComplaint.Domain.Entities;

public class SLAPolicy : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public ComplaintPriority Priority { get; set; }
    public int ResolutionHours { get; set; }
    public int WarningThresholdPercent { get; set; } = 75;
    public int EscalationIntervalHours { get; set; } = 24;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}
