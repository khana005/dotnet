using System.ComponentModel.DataAnnotations;
using ConsumerComplaint.Domain.Enums;

namespace ConsumerComplaint.Application.DTOs;

public class AnalyticsFilterDto
{
    public DateTime? FromDateUtc { get; set; }
    public DateTime? ToDateUtc { get; set; }
    public int? CategoryId { get; set; }
    public int Months { get; set; } = 6;
}

public class PublicAnalyticsOverviewDto
{
    public bool ContainsDemoSeedData { get; set; } = true;
    public string DataNotice { get; set; } = "Public analytics include anonymized, aggregated demonstration/seed data for showcase purposes.";
    public int TotalComplaints { get; set; }
    public int ResolvedComplaints { get; set; }
    public int PendingComplaints { get; set; }
    public int EscalatedComplaints { get; set; }
    public double AverageResolutionHours { get; set; }
    public double SlaCompliancePercent { get; set; }
    public double ResolutionRatePercent { get; set; }
    public int VerifiedCompaniesCount { get; set; }
    public IReadOnlyList<StatusDistributionDto> StatusBreakdown { get; set; } = Array.Empty<StatusDistributionDto>();
    public IReadOnlyList<CategoryStatsDto> TopCategories { get; set; } = Array.Empty<CategoryStatsDto>();
    public IReadOnlyList<CompanyComparisonDto> CompanyLeaderboard { get; set; } = Array.Empty<CompanyComparisonDto>();
    public IReadOnlyList<MonthlyTrendPointDto> MonthlyTrends { get; set; } = Array.Empty<MonthlyTrendPointDto>();
    public IReadOnlyList<ProductDefectTrendDto> DefectTrends { get; set; } = Array.Empty<ProductDefectTrendDto>();
}

public class StatusDistributionDto
{
    public string Status { get; set; } = string.Empty;
    public int Count { get; set; }
}

public class CategoryStatsDto
{
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public int TotalComplaints { get; set; }
    public int ResolvedCount { get; set; }
    public double PercentageShare { get; set; }
}

public class CompanyComparisonDto
{
    public int CompanyId { get; set; }
    public string CompanyName { get; set; } = string.Empty;
    public string Industry { get; set; } = string.Empty;
    public int TotalComplaints { get; set; }
    public int ResolvedComplaints { get; set; }
    public int EscalatedComplaints { get; set; }
    public double ResolutionRatePercent { get; set; }
    public double SlaCompliancePercent { get; set; }
    public double AverageResolutionHours { get; set; }
    public double AverageRating { get; set; }
}

public class MonthlyTrendPointDto
{
    public string MonthLabel { get; set; } = string.Empty;
    public int Year { get; set; }
    public int Month { get; set; }
    public int TotalFiled { get; set; }
    public int ResolvedCount { get; set; }
    public int EscalatedCount { get; set; }
    public double AverageResolutionHours { get; set; }
}

public class ProductDefectTrendDto
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string CompanyName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public bool IsMedicalDevice { get; set; }
    public int RecentComplaintCount { get; set; }
    public int EscalatedCount { get; set; }
}

public class AdminDashboardDto
{
    public int TotalUsers { get; set; }
    public int TotalConsumers { get; set; }
    public int TotalCompanies { get; set; }
    public int PendingCompanyVerifications { get; set; }
    public int TotalComplaints { get; set; }
    public int OverdueComplaints { get; set; }
    public int EscalatedComplaints { get; set; }
    public int ResolvedComplaints { get; set; }
    public double OverallSlaCompliancePercent { get; set; }
    public DateTime? LastSlaScanUtc { get; set; }
    public IReadOnlyList<ComplaintSummaryDto> OverdueList { get; set; } = Array.Empty<ComplaintSummaryDto>();
    public IReadOnlyList<EscalationHistoryDto> RecentEscalations { get; set; } = Array.Empty<EscalationHistoryDto>();
    public IReadOnlyList<AuditLogDto> RecentAuditLogs { get; set; } = Array.Empty<AuditLogDto>();
}

public class SlaPolicyDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public ComplaintPriority Priority { get; set; }
    public int ResolutionHours { get; set; }
    public int WarningThresholdPercent { get; set; }
    public int EscalationIntervalHours { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; }
}

public class UpdateSlaPolicyDto
{
    [Required, Range(1, 720)]
    public int ResolutionHours { get; set; }

    [Required, Range(10, 95)]
    public int WarningThresholdPercent { get; set; }

    [Required, Range(1, 240)]
    public int EscalationIntervalHours { get; set; }

    public bool IsActive { get; set; } = true;
}

public class AdminUserDto
{
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public bool IsSuspended { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class AuditLogDto
{
    public long Id { get; set; }
    public string? UserEmail { get; set; }
    public string? UserRole { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string? Details { get; set; }
    public string? IpAddress { get; set; }
    public string? CorrelationId { get; set; }
    public DateTime TimestampUtc { get; set; }
}

public class NotificationDto
{
    public int Id { get; set; }
    public int? ComplaintId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public NotificationType Type { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string? ActionUrl { get; set; }
}

public class PlatformSettingDto
{
    public int Id { get; set; }
    public string SettingKey { get; set; } = string.Empty;
    public string SettingValue { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
