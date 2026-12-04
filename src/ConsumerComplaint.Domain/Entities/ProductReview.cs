using ConsumerComplaint.Domain.Common;

namespace ConsumerComplaint.Domain.Entities;

public class ProductReview : BaseEntity
{
    public int ProductId { get; set; }
    public int ConsumerId { get; set; }
    public int ComplaintId { get; set; }
    public int Rating { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ReviewText { get; set; } = string.Empty;
    public bool WouldRecommend { get; set; }

    public Product Product { get; set; } = null!;
    public ConsumerProfile Consumer { get; set; } = null!;
    public Complaint Complaint { get; set; } = null!;
}
