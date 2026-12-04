using Microsoft.AspNetCore.Identity;

namespace ConsumerComplaint.Infrastructure.Identity;

public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;
    public bool IsSuspended { get; set; }
    public string PreferredLanguage { get; set; } = "en";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
