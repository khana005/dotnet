using ConsumerComplaint.Application.Common;
using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Application.Interfaces;
using ConsumerComplaint.Domain.Entities;
using ConsumerComplaint.Domain.Enums;
using ConsumerComplaint.Domain.Exceptions;
using ConsumerComplaint.Infrastructure.Identity;
using ConsumerComplaint.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ConsumerComplaint.Infrastructure.Services;

public class AdminService : IAdminService
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ISlaMonitorState _slaMonitorState;
    private readonly INotificationService _notifications;
    private readonly IAuditService _audit;

    public AdminService(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        ISlaMonitorState slaMonitorState,
        INotificationService notifications,
        IAuditService audit)
    {
        _db = db;
        _userManager = userManager;
        _slaMonitorState = slaMonitorState;
        _notifications = notifications;
        _audit = audit;
    }

    public async Task<AdminDashboardDto> GetAdminDashboardAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var totalUsers = await _userManager.Users.CountAsync(ct);
        var totalConsumers = await _db.ConsumerProfiles.CountAsync(ct);
        var totalCompanies = await _db.Companies.CountAsync(ct);
        var pendingCompanies = await _db.Companies.CountAsync(c => !c.IsVerified && c.IsActive, ct);

        var complaints = await _db.Complaints
            .AsNoTracking()
            .Include(c => c.Consumer)
            .Include(c => c.Company)
            .Include(c => c.Product)
            .Include(c => c.Category)
            .Include(c => c.AssignedRepresentative)
            .ToListAsync(ct);

        var resolved = complaints.Where(c => c.Status is ComplaintStatus.Resolved or ComplaintStatus.Closed).ToList();
        var overdue = complaints
            .Where(c => !ComplaintStatusExtensions.IsClosedOrResolved(c.Status) && c.SlaDeadlineUtc < now)
            .OrderBy(c => c.SlaDeadlineUtc)
            .ToList();
        var escalated = complaints.Count(c => c.EscalationLevel != EscalationLevel.None || c.Status == ComplaintStatus.Escalated);
        var slaMet = resolved.Count(c => (c.ResolvedAtUtc ?? c.UpdatedAtUtc) <= c.SlaDeadlineUtc);

        var recentEscalations = await _db.EscalationHistories
            .AsNoTracking()
            .OrderByDescending(e => e.EscalatedAtUtc)
            .Take(10)
            .Select(e => new EscalationHistoryDto
            {
                FromLevel = e.FromLevel,
                ToLevel = e.ToLevel,
                Reason = e.Reason,
                IsAutomatic = e.IsAutomatic,
                NotifiedRoles = e.NotifiedRoles,
                EscalatedAtUtc = e.EscalatedAtUtc
            }).ToListAsync(ct);

        var recentAudits = await _db.AuditLogs
            .AsNoTracking()
            .OrderByDescending(a => a.TimestampUtc)
            .Take(12)
            .Select(a => new AuditLogDto
            {
                Id = a.Id,
                UserEmail = a.UserEmail,
                UserRole = a.UserRole,
                Action = a.Action,
                EntityType = a.EntityType,
                EntityId = a.EntityId,
                Details = a.Details,
                IpAddress = a.IpAddress,
                CorrelationId = a.CorrelationId,
                TimestampUtc = a.TimestampUtc
            }).ToListAsync(ct);

        return new AdminDashboardDto
        {
            TotalUsers = totalUsers,
            TotalConsumers = totalConsumers,
            TotalCompanies = totalCompanies,
            PendingCompanyVerifications = pendingCompanies,
            TotalComplaints = complaints.Count,
            OverdueComplaints = overdue.Count,
            EscalatedComplaints = escalated,
            ResolvedComplaints = resolved.Count,
            OverallSlaCompliancePercent = resolved.Count == 0 ? 100 : Math.Round(slaMet * 100.0 / resolved.Count, 1),
            LastSlaScanUtc = _slaMonitorState.LastScanUtc,
            OverdueList = overdue.Take(10).Select(c => new ComplaintSummaryDto
            {
                Id = c.Id,
                ReferenceNumber = c.ReferenceNumber,
                Title = c.Title,
                ConsumerName = c.Consumer.FullName,
                CompanyId = c.CompanyId,
                CompanyName = c.Company.Name,
                ProductName = c.Product.Name,
                CategoryName = c.Category.Name,
                Priority = c.Priority,
                Status = c.Status,
                EscalationLevel = c.EscalationLevel,
                CreatedAtUtc = c.CreatedAtUtc,
                SlaDeadlineUtc = c.SlaDeadlineUtc,
                AssignedRepresentativeName = c.AssignedRepresentative?.FullName
            }).ToList(),
            RecentEscalations = recentEscalations,
            RecentAuditLogs = recentAudits
        };
    }

    public async Task<PagedResult<AdminUserDto>> GetUsersAsync(string? search, string? role, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        var query = _userManager.Users.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(u => u.FullName.Contains(term) || (u.Email != null && u.Email.Contains(term)));
        }

        var users = await query.OrderByDescending(u => u.CreatedAtUtc).ToListAsync(ct);
        var mapped = new List<AdminUserDto>();

        foreach (var u in users)
        {
            var roles = await _userManager.GetRolesAsync(u);
            var primaryRole = roles.FirstOrDefault() ?? UserRoles.Consumer;
            if (!string.IsNullOrWhiteSpace(role) && !string.Equals(primaryRole, role, StringComparison.OrdinalIgnoreCase))
                continue;

            mapped.Add(new AdminUserDto
            {
                UserId = u.Id,
                FullName = u.FullName,
                Email = u.Email ?? string.Empty,
                Role = primaryRole,
                IsSuspended = u.IsSuspended,
                CreatedAtUtc = u.CreatedAtUtc
            });
        }

        var p = Math.Max(1, page);
        var ps = Math.Clamp(pageSize, 1, 100);
        return new PagedResult<AdminUserDto>
        {
            Items = mapped.Skip((p - 1) * ps).Take(ps).ToList(),
            Page = p,
            PageSize = ps,
            TotalCount = mapped.Count
        };
    }

    public async Task ToggleUserSuspensionAsync(string targetUserId, string adminUserId, bool suspend, CancellationToken ct = default)
    {
        if (targetUserId == adminUserId)
            throw new DomainException("Administrators cannot suspend their own account.");

        var user = await _userManager.FindByIdAsync(targetUserId)
            ?? throw new NotFoundException("User", targetUserId);

        user.IsSuspended = suspend;
        user.LockoutEnabled = true;
        user.LockoutEnd = suspend ? DateTimeOffset.UtcNow.AddYears(10) : null;
        await _userManager.UpdateAsync(user);

        var admin = await _userManager.FindByIdAsync(adminUserId);
        await _audit.LogAsync(
            adminUserId,
            admin?.Email,
            UserRoles.Admin,
            suspend ? "UserSuspended" : "UserReactivated",
            "ApplicationUser",
            user.Id,
            $"{(suspend ? "Suspended" : "Reactivated")} user {user.Email}.",
            ct: ct);
    }

    public async Task<IReadOnlyList<CompanyPublicDto>> GetAllCompaniesForAdminAsync(CancellationToken ct = default)
    {
        return await _db.Companies
            .AsNoTracking()
            .OrderBy(c => c.IsVerified)
            .ThenBy(c => c.Name)
            .Select(c => new CompanyPublicDto
            {
                Id = c.Id,
                Name = c.Name,
                RegistrationNumber = c.RegistrationNumber,
                Industry = c.Industry,
                SupportEmail = c.SupportEmail,
                WebsiteUrl = c.WebsiteUrl,
                HeadquartersCity = c.HeadquartersCity,
                Description = c.Description,
                IsVerified = c.IsVerified,
                TotalComplaints = c.Complaints.Count,
                ResolvedComplaints = c.Complaints.Count(x => x.Status == ComplaintStatus.Resolved || x.Status == ComplaintStatus.Closed)
            })
            .ToListAsync(ct);
    }

    public async Task VerifyCompanyAsync(int companyId, string adminUserId, bool isVerified, CancellationToken ct = default)
    {
        var company = await _db.Companies.FirstOrDefaultAsync(c => c.Id == companyId, ct)
            ?? throw new NotFoundException(nameof(Company), companyId);

        company.IsVerified = isVerified;
        company.VerifiedAtUtc = isVerified ? DateTime.UtcNow : null;
        await _db.SaveChangesAsync(ct);

        var admin = await _userManager.FindByIdAsync(adminUserId);
        await _audit.LogAsync(
            adminUserId,
            admin?.Email,
            UserRoles.Admin,
            isVerified ? "CompanyVerified" : "CompanyUnverified",
            nameof(Company),
            company.Id.ToString(),
            $"Company '{company.Name}' verification set to {isVerified}.",
            ct: ct);
    }

    public async Task<CategoryDto> CreateOrUpdateCategoryAsync(
        int? id,
        string name,
        string? description,
        string iconCss,
        int? parentCategoryId,
        ComplaintPriority defaultPriority,
        bool isMedTech,
        bool isActive,
        string adminUserId,
        CancellationToken ct = default)
    {
        ComplaintCategory entity;
        if (id.HasValue && id.Value > 0)
        {
            entity = await _db.ComplaintCategories.FirstOrDefaultAsync(c => c.Id == id.Value, ct)
                ?? throw new NotFoundException(nameof(ComplaintCategory), id.Value);
        }
        else
        {
            entity = new ComplaintCategory();
            _db.ComplaintCategories.Add(entity);
        }

        entity.Name = name.Trim();
        entity.Description = description?.Trim();
        entity.IconCss = string.IsNullOrWhiteSpace(iconCss) ? "bi-tag" : iconCss.Trim();
        entity.ParentCategoryId = parentCategoryId;
        entity.DefaultPriority = defaultPriority;
        entity.IsMedTechCategory = isMedTech;
        entity.IsActive = isActive;

        await _db.SaveChangesAsync(ct);

        var admin = await _userManager.FindByIdAsync(adminUserId);
        await _audit.LogAsync(
            adminUserId,
            admin?.Email,
            UserRoles.Admin,
            id.HasValue ? "CategoryUpdated" : "CategoryCreated",
            nameof(ComplaintCategory),
            entity.Id.ToString(),
            $"Category '{entity.Name}' saved.",
            ct: ct);

        return new CategoryDto
        {
            Id = entity.Id,
            Name = entity.Name,
            Description = entity.Description,
            IconCss = entity.IconCss,
            ParentCategoryId = entity.ParentCategoryId,
            IsMedTechCategory = entity.IsMedTechCategory,
            IsActive = entity.IsActive
        };
    }

    public async Task AssignComplaintAsync(int complaintId, string? assignAdminUserId, int? assignRepresentativeId, string actorAdminUserId, CancellationToken ct = default)
    {
        var complaint = await _db.Complaints.FirstOrDefaultAsync(c => c.Id == complaintId, ct)
            ?? throw new NotFoundException(nameof(Complaint), complaintId);

        if (!string.IsNullOrWhiteSpace(assignAdminUserId))
            complaint.AssignedAdminUserId = assignAdminUserId;

        if (assignRepresentativeId.HasValue)
        {
            var rep = await _db.CompanyRepresentatives.FirstOrDefaultAsync(r => r.Id == assignRepresentativeId.Value && r.CompanyId == complaint.CompanyId, ct)
                ?? throw new DomainException("Representative does not belong to the complaint's company.");
            complaint.AssignedRepresentativeId = rep.Id;
        }

        await _db.SaveChangesAsync(ct);

        if (!string.IsNullOrWhiteSpace(assignAdminUserId))
        {
            await _notifications.CreateNotificationAsync(
                assignAdminUserId,
                $"Complaint Assigned ({complaint.ReferenceNumber})",
                $"Complaint '{complaint.Title}' has been assigned to you for administrative oversight.",
                NotificationType.SystemAlert,
                complaint.Id,
                $"/Admin/ComplaintDetails/{complaint.Id}",
                ct: ct);
        }

        var admin = await _userManager.FindByIdAsync(actorAdminUserId);
        await _audit.LogAsync(
            actorAdminUserId,
            admin?.Email,
            UserRoles.Admin,
            "ComplaintAssigned",
            nameof(Complaint),
            complaint.Id.ToString(),
            $"Assigned complaint {complaint.ReferenceNumber} (Admin={assignAdminUserId}, RepId={assignRepresentativeId}).",
            ct: ct);
    }

    public async Task<IReadOnlyList<SlaPolicyDto>> GetSlaPoliciesAsync(CancellationToken ct = default)
    {
        return await _db.SLAPolicies
            .AsNoTracking()
            .OrderBy(p => p.Priority)
            .Select(p => new SlaPolicyDto
            {
                Id = p.Id,
                Name = p.Name,
                Priority = p.Priority,
                ResolutionHours = p.ResolutionHours,
                WarningThresholdPercent = p.WarningThresholdPercent,
                EscalationIntervalHours = p.EscalationIntervalHours,
                Description = p.Description,
                IsActive = p.IsActive
            }).ToListAsync(ct);
    }

    public async Task<SlaPolicyDto> UpdateSlaPolicyAsync(int policyId, UpdateSlaPolicyDto dto, string adminUserId, CancellationToken ct = default)
    {
        var policy = await _db.SLAPolicies.FirstOrDefaultAsync(p => p.Id == policyId, ct)
            ?? throw new NotFoundException(nameof(SLAPolicy), policyId);

        policy.ResolutionHours = dto.ResolutionHours;
        policy.WarningThresholdPercent = dto.WarningThresholdPercent;
        policy.EscalationIntervalHours = dto.EscalationIntervalHours;
        policy.IsActive = dto.IsActive;
        await _db.SaveChangesAsync(ct);

        var admin = await _userManager.FindByIdAsync(adminUserId);
        await _audit.LogAsync(
            adminUserId,
            admin?.Email,
            UserRoles.Admin,
            "SlaPolicyUpdated",
            nameof(SLAPolicy),
            policy.Id.ToString(),
            $"Updated SLA Policy '{policy.Name}' ({policy.Priority}) to {policy.ResolutionHours}h.",
            ct: ct);

        return new SlaPolicyDto
        {
            Id = policy.Id,
            Name = policy.Name,
            Priority = policy.Priority,
            ResolutionHours = policy.ResolutionHours,
            WarningThresholdPercent = policy.WarningThresholdPercent,
            EscalationIntervalHours = policy.EscalationIntervalHours,
            Description = policy.Description,
            IsActive = policy.IsActive
        };
    }

    public async Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(string? entityType, string? search, int page = 1, int pageSize = 30, CancellationToken ct = default)
    {
        var query = _db.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(entityType))
            query = query.Where(a => a.EntityType == entityType);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(a =>
                a.Action.Contains(term) ||
                (a.UserEmail != null && a.UserEmail.Contains(term)) ||
                (a.Details != null && a.Details.Contains(term)));
        }

        var total = await query.CountAsync(ct);
        var p = Math.Max(1, page);
        var ps = Math.Clamp(pageSize, 1, 100);

        var items = await query
            .OrderByDescending(a => a.TimestampUtc)
            .Skip((p - 1) * ps)
            .Take(ps)
            .Select(a => new AuditLogDto
            {
                Id = a.Id,
                UserEmail = a.UserEmail,
                UserRole = a.UserRole,
                Action = a.Action,
                EntityType = a.EntityType,
                EntityId = a.EntityId,
                Details = a.Details,
                IpAddress = a.IpAddress,
                CorrelationId = a.CorrelationId,
                TimestampUtc = a.TimestampUtc
            }).ToListAsync(ct);

        return new PagedResult<AuditLogDto>
        {
            Items = items,
            Page = p,
            PageSize = ps,
            TotalCount = total
        };
    }

    public async Task<IReadOnlyList<PlatformSettingDto>> GetPlatformSettingsAsync(CancellationToken ct = default)
    {
        return await _db.PlatformSettings
            .AsNoTracking()
            .OrderBy(s => s.SettingKey)
            .Select(s => new PlatformSettingDto
            {
                Id = s.Id,
                SettingKey = s.SettingKey,
                SettingValue = s.SettingValue,
                Description = s.Description,
                UpdatedAtUtc = s.UpdatedAtUtc
            }).ToListAsync(ct);
    }

    public async Task UpdatePlatformSettingAsync(string key, string value, string adminUserId, CancellationToken ct = default)
    {
        var setting = await _db.PlatformSettings.FirstOrDefaultAsync(s => s.SettingKey == key, ct);
        if (setting is null)
        {
            setting = new PlatformSetting { SettingKey = key, SettingValue = value, UpdatedByUserId = adminUserId };
            _db.PlatformSettings.Add(setting);
        }
        else
        {
            setting.SettingValue = value;
            setting.UpdatedByUserId = adminUserId;
        }
        await _db.SaveChangesAsync(ct);

        var admin = await _userManager.FindByIdAsync(adminUserId);
        await _audit.LogAsync(
            adminUserId,
            admin?.Email,
            UserRoles.Admin,
            "PlatformSettingUpdated",
            nameof(PlatformSetting),
            setting.Id.ToString(),
            $"Setting '{key}' updated to '{value}'.",
            ct: ct);
    }

    public async Task<IReadOnlyList<EscalationHistoryDto>> GetEscalationHistoryAsync(int take = 50, CancellationToken ct = default)
    {
        return await _db.EscalationHistories
            .AsNoTracking()
            .OrderByDescending(e => e.EscalatedAtUtc)
            .Take(take)
            .Select(e => new EscalationHistoryDto
            {
                FromLevel = e.FromLevel,
                ToLevel = e.ToLevel,
                Reason = e.Reason,
                IsAutomatic = e.IsAutomatic,
                NotifiedRoles = e.NotifiedRoles,
                EscalatedAtUtc = e.EscalatedAtUtc
            }).ToListAsync(ct);
    }
}
