using ConsumerComplaint.Domain.Common;

namespace ConsumerComplaint.Domain.Entities;

public class ConsumerProfile : BaseEntity
{
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? AddressLine { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? PostalCode { get; set; }

    public ICollection<Complaint> Complaints { get; set; } = new List<Complaint>();
    public ICollection<ComplaintFeedback> Feedbacks { get; set; } = new List<ComplaintFeedback>();
    public ICollection<ProductReview> ProductReviews { get; set; } = new List<ProductReview>();
}
