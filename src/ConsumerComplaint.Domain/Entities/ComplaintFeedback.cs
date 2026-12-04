using ConsumerComplaint.Domain.Common;

namespace ConsumerComplaint.Domain.Entities;

public class ComplaintFeedback : BaseEntity
{
    public int ComplaintId { get; set; }
    public int ConsumerId { get; set; }
    public int Rating { get; set; } // 1 to 5
    public int ResponseSpeedRating { get; set; } // 1 to 5
    public string? Comments { get; set; }
    public bool WouldRecommend { get; set; }

    public Complaint Complaint { get; set; } = null!;
    public ConsumerProfile Consumer { get; set; } = null!;
}
