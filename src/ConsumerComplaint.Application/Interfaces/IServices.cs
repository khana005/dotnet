using ConsumerComplaint.Application.Common;
using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Domain.Enums;

namespace ConsumerComplaint.Application.Interfaces;

public interface IComplaintService
{
    Task<ComplaintDetailDto> CreateComplaintAsync(string consumerUserId, CreateComplaintDto dto, IReadOnlyList<FileUploadRequest>? attachments = null, CancellationToken ct = default);
    Task<ComplaintDetailDto> GetComplaintByIdAsync(int id, string currentUserId, IReadOnlyList<string> roles, CancellationToken ct = default);
    Task<PublicComplaintTrackingDto?> TrackByReferenceAsync(string referenceNumber, CancellationToken ct = default);
    Task<PagedResult<ComplaintSummaryDto>> GetConsumerComplaintsAsync(string consumerUserId, ComplaintFilterDto filter, CancellationToken ct = default);
    Task<PagedResult<ComplaintSummaryDto>> GetComplaintsAsync(ComplaintFilterDto filter, string currentUserId, IReadOnlyList<string> roles, CancellationToken ct = default);
    Task<ComplaintDetailDto> UpdateStatusAsync(int complaintId, string actorUserId, IReadOnlyList<string> roles, UpdateComplaintStatusDto dto, CancellationToken ct = default);
    Task<ComplaintDetailDto> ResolveComplaintAsync(int complaintId, string actorUserId, IReadOnlyList<string> roles, ResolveComplaintDto dto, CancellationToken ct = default);
    Task<ComplaintDetailDto> EscalateComplaintAsync(int complaintId, string actorUserId, IReadOnlyList<string> roles, EscalateComplaintDto dto, CancellationToken ct = default);
    Task<ComplaintDetailDto> ReopenComplaintAsync(int complaintId, string consumerUserId, ReopenComplaintDto dto, CancellationToken ct = default);
    Task<ComplaintMessageDto> AddMessageAsync(int complaintId, string senderUserId, IReadOnlyList<string> roles, AddComplaintMessageDto dto, CancellationToken ct = default);
    Task<ComplaintAttachmentDto> AddAttachmentAsync(int complaintId, string uploaderUserId, IReadOnlyList<string> roles, FileUploadRequest file, AttachmentType type, bool isInternalOnly, CancellationToken ct = default);
    Task<(Stream Content, string ContentType, string FileName)> DownloadAttachmentAsync(int attachmentId, string currentUserId, IReadOnlyList<string> roles, CancellationToken ct = default);
    Task<ComplaintFeedbackDto> SubmitFeedbackAsync(int complaintId, string consumerUserId, SubmitFeedbackDto dto, CancellationToken ct = default);
    Task<int?> DetectPotentialDuplicateAsync(int consumerId, int companyId, int productId, string title, CancellationToken ct = default);
}

public interface ICompanyService
{
    Task<IReadOnlyList<CompanyPublicDto>> GetPublicCompaniesAsync(string? search = null, bool verifiedOnly = true, CancellationToken ct = default);
    Task<CompanyPublicDto?> GetCompanyByIdAsync(int companyId, CancellationToken ct = default);
    Task<IReadOnlyList<ProductDto>> GetProductsByCompanyAsync(int companyId, CancellationToken ct = default);
    Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(bool includeInactive = false, CancellationToken ct = default);
    Task<CompanyDashboardDto> GetCompanyDashboardAsync(string repUserId, CancellationToken ct = default);
}

public interface IProductReviewService
{
    Task<IReadOnlyList<ProductReviewDto>> GetProductReviewsAsync(int productId, CancellationToken ct = default);
    Task<ProductReviewDto?> GetConsumerProductReviewAsync(int productId, string consumerUserId, CancellationToken ct = default);
    Task<ProductReviewDto> SubmitProductReviewAsync(int productId, string consumerUserId, SubmitProductReviewDto dto, CancellationToken ct = default);
}

public interface IAnalyticsService
{
    Task<PublicAnalyticsOverviewDto> GetPublicOverviewAsync(AnalyticsFilterDto filter, CancellationToken ct = default);
    Task<IReadOnlyList<MonthlyTrendPointDto>> GetMonthlyTrendsAsync(AnalyticsFilterDto filter, CancellationToken ct = default);
    Task<IReadOnlyList<CategoryStatsDto>> GetCategoryStatsAsync(AnalyticsFilterDto filter, CancellationToken ct = default);
    Task<IReadOnlyList<CompanyComparisonDto>> GetCompanyComparisonAsync(AnalyticsFilterDto filter, CancellationToken ct = default);
}

public interface IAdminService
{
    Task<AdminDashboardDto> GetAdminDashboardAsync(CancellationToken ct = default);
    Task<PagedResult<AdminUserDto>> GetUsersAsync(string? search, string? role, int page = 1, int pageSize = 20, CancellationToken ct = default);
    Task ToggleUserSuspensionAsync(string targetUserId, string adminUserId, bool suspend, CancellationToken ct = default);
    Task<IReadOnlyList<CompanyPublicDto>> GetAllCompaniesForAdminAsync(CancellationToken ct = default);
    Task VerifyCompanyAsync(int companyId, string adminUserId, bool isVerified, CancellationToken ct = default);
    Task<CategoryDto> CreateOrUpdateCategoryAsync(int? id, string name, string? description, string iconCss, int? parentCategoryId, ComplaintPriority defaultPriority, bool isMedTech, bool isActive, string adminUserId, CancellationToken ct = default);
    Task AssignComplaintAsync(int complaintId, string? assignAdminUserId, int? assignRepresentativeId, string actorAdminUserId, CancellationToken ct = default);
    Task<IReadOnlyList<SlaPolicyDto>> GetSlaPoliciesAsync(CancellationToken ct = default);
    Task<SlaPolicyDto> UpdateSlaPolicyAsync(int policyId, UpdateSlaPolicyDto dto, string adminUserId, CancellationToken ct = default);
    Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(string? entityType, string? search, int page = 1, int pageSize = 30, CancellationToken ct = default);
    Task<IReadOnlyList<PlatformSettingDto>> GetPlatformSettingsAsync(CancellationToken ct = default);
    Task UpdatePlatformSettingAsync(string key, string value, string adminUserId, CancellationToken ct = default);
    Task<IReadOnlyList<EscalationHistoryDto>> GetEscalationHistoryAsync(int take = 50, CancellationToken ct = default);
}

public interface ISlaEvaluationService
{
    Task<SlaScanResult> EvaluateSlaAndEscalateAsync(CancellationToken ct = default);
}

public record SlaScanResult(DateTime ScannedAtUtc, int EvaluatedCount, int WarningsSent, int EscalationsTriggered, int FailuresCount);

public interface ISlaMonitorState
{
    DateTime? LastScanUtc { get; }
    int LastEvaluatedCount { get; }
    int LastOverdueCount { get; }
    int LastEscalationsTriggered { get; }
    string EngineStatus { get; }
    void UpdateScan(DateTime scanUtc, int evaluated, int overdue, int escalated, string status);
}

public interface INotificationService
{
    Task CreateNotificationAsync(string userId, string title, string message, NotificationType type, int? complaintId = null, string? actionUrl = null, NotificationChannel channel = NotificationChannel.InApp, CancellationToken ct = default);
    Task<IReadOnlyList<NotificationDto>> GetUserNotificationsAsync(string userId, bool unreadOnly = false, int take = 30, CancellationToken ct = default);
    Task<int> GetUnreadCountAsync(string userId, CancellationToken ct = default);
    Task MarkAsReadAsync(int notificationId, string userId, CancellationToken ct = default);
    Task MarkAllAsReadAsync(string userId, CancellationToken ct = default);
}

public interface IFileStorageService
{
    Task<StoredFileResult> SaveFileAsync(FileUploadRequest file, CancellationToken ct = default);
    Task<Stream> OpenReadAsync(string storedFileName, CancellationToken ct = default);
    Task DeleteIfExistsAsync(string storedFileName, CancellationToken ct = default);
}

public interface IAuditService
{
    Task LogAsync(string? userId, string? userEmail, string? userRole, string action, string entityType, string entityId, string? details = null, string? ipAddress = null, string? correlationId = null, CancellationToken ct = default);
}

public interface IQrCodeService
{
    string GenerateSvgQrCode(string payloadText);
    byte[] GeneratePngQrCode(string payloadText);
}

public interface IPdfReportService
{
    byte[] GenerateComplaintAcknowledgementPdf(ComplaintDetailDto complaint, string trackingUrl);
}

public interface IExportService
{
    byte[] ExportComplaintsToCsv(IEnumerable<ComplaintSummaryDto> complaints);
}
