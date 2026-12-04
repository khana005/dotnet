using ConsumerComplaint.Domain.Common;

namespace ConsumerComplaint.Domain.Entities;

public class PlatformSetting : BaseEntity
{
    public string SettingKey { get; set; } = string.Empty;
    public string SettingValue { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? UpdatedByUserId { get; set; }
}
