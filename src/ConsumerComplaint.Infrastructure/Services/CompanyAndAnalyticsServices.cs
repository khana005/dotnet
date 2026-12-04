using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Application.Interfaces;
using ConsumerComplaint.Domain.Enums;
using ConsumerComplaint.Domain.Exceptions;
using ConsumerComplaint.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ConsumerComplaint.Infrastructure.Services;

public class CompanyService : ICompanyService
{
    private readonly ApplicationDbContext _db;

    public CompanyService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<CompanyPublicDto>> GetPublicCompaniesAsync(string? search = null, bool verifiedOnly = true, CancellationToken ct = default)
    {
        var query = _db.Companies.AsNoTracking().Where(c => c.IsActive);
        if (verifiedOnly)
            query = query.Where(c => c.IsVerified);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(c => c.Name.Contains(term) || c.Industry.Contains(term) || c.RegistrationNumber.Contains(term));
        }

        var companies = await query
            .Include(c => c.Complaints).ThenInclude(cmp => cmp.Feedback)
            .OrderBy(c => c.Name)
            .ToListAsync(ct);

        return companies.Select(c =>
        {
            var total = c.Complaints.Count;
            var resolved = c.Complaints.Count(x => x.Status is ComplaintStatus.Resolved or ComplaintStatus.Closed);
            var slaMet = c.Complaints.Count(x =>
                (x.Status is ComplaintStatus.Resolved or ComplaintStatus.Closed)
                && (x.ResolvedAtUtc ?? x.UpdatedAtUtc) <= x.SlaDeadlineUtc);
            var ratings = c.Complaints.Where(x => x.Feedback != null).Select(x => x.Feedback!.Rating).ToList();

            return new CompanyPublicDto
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
                TotalComplaints = total,
                ResolvedComplaints = resolved,
                ResolutionRatePercent = total == 0 ? 100 : Math.Round(resolved * 100.0 / total, 1),
                SlaCompliancePercent = resolved == 0 ? 100 : Math.Round(slaMet * 100.0 / resolved, 1),
                AverageRating = ratings.Count == 0 ? 0 : Math.Round(ratings.Average(), 1)
            };
        }).ToList();
    }

    public async Task<CompanyPublicDto?> GetCompanyByIdAsync(int companyId, CancellationToken ct = default)
    {
        var all = await GetPublicCompaniesAsync(verifiedOnly: false, ct: ct);
        return all.FirstOrDefault(c => c.Id == companyId);
    }

    public async Task<IReadOnlyList<ProductDto>> GetProductsByCompanyAsync(int companyId, CancellationToken ct = default)
    {
        return await _db.Products
            .AsNoTracking()
            .Where(p => p.CompanyId == companyId && p.IsActive)
            .OrderBy(p => p.Name)
            .Select(p => new ProductDto
            {
                Id = p.Id,
                CompanyId = p.CompanyId,
                CompanyName = p.Company.Name,
                CategoryId = p.CategoryId,
                CategoryName = p.Category.Name,
                Name = p.Name,
                SkuOrModel = p.SkuOrModel,
                IsMedicalDevice = p.IsMedicalDevice,
                ManufacturerName = p.ManufacturerName
            })
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(bool includeInactive = false, CancellationToken ct = default)
    {
        var query = _db.ComplaintCategories.AsNoTracking();
        if (!includeInactive)
            query = query.Where(c => c.IsActive);

        return await query
            .OrderBy(c => c.ParentCategoryId.HasValue)
            .ThenBy(c => c.Name)
            .Select(c => new CategoryDto
            {
                Id = c.Id,
                Name = c.Name,
                Description = c.Description,
                IconCss = c.IconCss,
                ParentCategoryId = c.ParentCategoryId,
                ParentCategoryName = c.ParentCategory != null ? c.ParentCategory.Name : null,
                IsMedTechCategory = c.IsMedTechCategory,
                IsActive = c.IsActive,
                ComplaintCount = c.Complaints.Count
            })
            .ToListAsync(ct);
    }

    public async Task<CompanyDashboardDto> GetCompanyDashboardAsync(string repUserId, CancellationToken ct = default)
    {
        var rep = await _db.CompanyRepresentatives
            .AsNoTracking()
            .Include(r => r.Company)
            .FirstOrDefaultAsync(r => r.UserId == repUserId && r.IsActive, ct)
            ?? throw new NotFoundException("CompanyRepresentative", repUserId);

        var now = DateTime.UtcNow;
        var complaints = await _db.Complaints
            .AsNoTracking()
            .Include(c => c.Consumer)
            .Include(c => c.Product)
            .Include(c => c.Category)
            .Include(c => c.AssignedRepresentative)
            .Include(c => c.Feedback)
            .Where(c => c.CompanyId == rep.CompanyId)
            .OrderByDescending(c => c.CreatedAtUtc)
            .ToListAsync(ct);

        var total = complaints.Count;
        var resolvedList = complaints.Where(c => c.Status is ComplaintStatus.Resolved or ComplaintStatus.Closed).ToList();
        var openList = complaints.Where(c => !ComplaintStatusExtensions.IsClosedOrResolved(c.Status)).ToList();
        var overdue = openList.Count(c => c.SlaDeadlineUtc < now);
        var escalated = complaints.Count(c => c.EscalationLevel != EscalationLevel.None || c.Status == ComplaintStatus.Escalated);
        var slaMet = resolvedList.Count(c => (c.ResolvedAtUtc ?? c.UpdatedAtUtc) <= c.SlaDeadlineUtc);

        var avgHours = resolvedList.Count == 0
            ? 0
            : Math.Round(resolvedList.Average(c => ((c.ResolvedAtUtc ?? c.UpdatedAtUtc) - c.CreatedAtUtc).TotalHours), 1);

        var ratings = complaints.Where(c => c.Feedback != null).Select(c => c.Feedback!.Rating).ToList();

        return new CompanyDashboardDto
        {
            CompanyId = rep.CompanyId,
            CompanyName = rep.Company.Name,
            IsVerified = rep.Company.IsVerified,
            TotalAssigned = total,
            OpenComplaints = openList.Count,
            OverdueComplaints = overdue,
            EscalatedComplaints = escalated,
            ResolvedComplaints = resolvedList.Count,
            SlaCompliancePercent = resolvedList.Count == 0 ? 100 : Math.Round(slaMet * 100.0 / resolvedList.Count, 1),
            AverageResolutionHours = avgHours,
            AverageFeedbackRating = ratings.Count == 0 ? 0 : Math.Round(ratings.Average(), 1),
            RecentComplaints = complaints.Take(10).Select(c => new ComplaintSummaryDto
            {
                Id = c.Id,
                ReferenceNumber = c.ReferenceNumber,
                Title = c.Title,
                ConsumerName = c.Consumer.FullName,
                CompanyId = c.CompanyId,
                CompanyName = rep.Company.Name,
                ProductName = c.Product.Name,
                CategoryName = c.Category.Name,
                Priority = c.Priority,
                Status = c.Status,
                EscalationLevel = c.EscalationLevel,
                CreatedAtUtc = c.CreatedAtUtc,
                SlaDeadlineUtc = c.SlaDeadlineUtc,
                AssignedRepresentativeName = c.AssignedRepresentative?.FullName
            }).ToList()
        };
    }
}

public class AnalyticsService : IAnalyticsService
{
    private readonly ApplicationDbContext _db;

    public AnalyticsService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<PublicAnalyticsOverviewDto> GetPublicOverviewAsync(AnalyticsFilterDto filter, CancellationToken ct = default)
    {
        var query = ApplyFilters(_db.Complaints.AsNoTracking(), filter);

        var complaints = await query
            .Include(c => c.Category)
            .Include(c => c.Company)
            .Include(c => c.Product)
            .Include(c => c.Feedback)
            .ToListAsync(ct);

        var total = complaints.Count;
        var resolved = complaints.Where(c => c.Status is ComplaintStatus.Resolved or ComplaintStatus.Closed).ToList();
        var escalated = complaints.Count(c => c.EscalationLevel != EscalationLevel.None || c.Status == ComplaintStatus.Escalated);
        var pending = complaints.Count(c => !ComplaintStatusExtensions.IsClosedOrResolved(c.Status));
        var slaMet = resolved.Count(c => (c.ResolvedAtUtc ?? c.UpdatedAtUtc) <= c.SlaDeadlineUtc);

        var avgResHours = resolved.Count == 0
            ? 0
            : Math.Round(resolved.Average(c => Math.Max(0.5, ((c.ResolvedAtUtc ?? c.UpdatedAtUtc) - c.CreatedAtUtc).TotalHours)), 1);

        var verifiedCompanies = await _db.Companies.AsNoTracking().CountAsync(c => c.IsVerified && c.IsActive, ct);

        var statusBreakdown = complaints
            .GroupBy(c => c.Status.ToString())
            .Select(g => new StatusDistributionDto { Status = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ToList();

        var topCategories = complaints
            .GroupBy(c => new { c.CategoryId, c.Category.Name })
            .Select(g => new CategoryStatsDto
            {
                CategoryId = g.Key.CategoryId,
                CategoryName = g.Key.Name,
                TotalComplaints = g.Count(),
                ResolvedCount = g.Count(x => x.Status is ComplaintStatus.Resolved or ComplaintStatus.Closed),
                PercentageShare = total == 0 ? 0 : Math.Round(g.Count() * 100.0 / total, 1)
            })
            .OrderByDescending(x => x.TotalComplaints)
            .ToList();

        var companyLeaderboard = complaints
            .GroupBy(c => new { c.CompanyId, c.Company.Name, c.Company.Industry })
            .Select(g =>
            {
                var compTotal = g.Count();
                var compRes = g.Where(x => x.Status is ComplaintStatus.Resolved or ComplaintStatus.Closed).ToList();
                var compSlaMet = compRes.Count(x => (x.ResolvedAtUtc ?? x.UpdatedAtUtc) <= x.SlaDeadlineUtc);
                var ratings = g.Where(x => x.Feedback != null).Select(x => x.Feedback!.Rating).ToList();

                return new CompanyComparisonDto
                {
                    CompanyId = g.Key.CompanyId,
                    CompanyName = g.Key.Name,
                    Industry = g.Key.Industry,
                    TotalComplaints = compTotal,
                    ResolvedComplaints = compRes.Count,
                    EscalatedComplaints = g.Count(x => x.EscalationLevel != EscalationLevel.None || x.Status == ComplaintStatus.Escalated),
                    ResolutionRatePercent = compTotal == 0 ? 100 : Math.Round(compRes.Count * 100.0 / compTotal, 1),
                    SlaCompliancePercent = compRes.Count == 0 ? 100 : Math.Round(compSlaMet * 100.0 / compRes.Count, 1),
                    AverageResolutionHours = compRes.Count == 0 ? 0 : Math.Round(compRes.Average(x => Math.Max(0.5, ((x.ResolvedAtUtc ?? x.UpdatedAtUtc) - x.CreatedAtUtc).TotalHours)), 1),
                    AverageRating = ratings.Count == 0 ? 0 : Math.Round(ratings.Average(), 1)
                };
            })
            .OrderByDescending(x => x.SlaCompliancePercent)
            .ThenByDescending(x => x.ResolutionRatePercent)
            .ToList();

        var monthlyTrends = BuildMonthlyTrends(complaints, filter.Months);

        var defectTrends = complaints
            .Where(c => c.CreatedAtUtc >= DateTime.UtcNow.AddDays(-60))
            .GroupBy(c => new { c.ProductId, ProductName = c.Product.Name, CompanyName = c.Company.Name, CategoryName = c.Category.Name, c.Product.IsMedicalDevice })
            .Select(g => new ProductDefectTrendDto
            {
                ProductId = g.Key.ProductId,
                ProductName = g.Key.ProductName,
                CompanyName = g.Key.CompanyName,
                CategoryName = g.Key.CategoryName,
                IsMedicalDevice = g.Key.IsMedicalDevice,
                RecentComplaintCount = g.Count(),
                EscalatedCount = g.Count(x => x.EscalationLevel != EscalationLevel.None || x.Status == ComplaintStatus.Escalated)
            })
            .OrderByDescending(x => x.RecentComplaintCount)
            .Take(6)
            .ToList();

        return new PublicAnalyticsOverviewDto
        {
            ContainsDemoSeedData = true,
            TotalComplaints = total,
            ResolvedComplaints = resolved.Count,
            PendingComplaints = pending,
            EscalatedComplaints = escalated,
            AverageResolutionHours = avgResHours,
            SlaCompliancePercent = resolved.Count == 0 ? 100 : Math.Round(slaMet * 100.0 / resolved.Count, 1),
            ResolutionRatePercent = total == 0 ? 0 : Math.Round(resolved.Count * 100.0 / total, 1),
            VerifiedCompaniesCount = verifiedCompanies,
            StatusBreakdown = statusBreakdown,
            TopCategories = topCategories,
            CompanyLeaderboard = companyLeaderboard,
            MonthlyTrends = monthlyTrends,
            DefectTrends = defectTrends
        };
    }

    public async Task<IReadOnlyList<MonthlyTrendPointDto>> GetMonthlyTrendsAsync(AnalyticsFilterDto filter, CancellationToken ct = default)
    {
        var overview = await GetPublicOverviewAsync(filter, ct);
        return overview.MonthlyTrends;
    }

    public async Task<IReadOnlyList<CategoryStatsDto>> GetCategoryStatsAsync(AnalyticsFilterDto filter, CancellationToken ct = default)
    {
        var overview = await GetPublicOverviewAsync(filter, ct);
        return overview.TopCategories;
    }

    public async Task<IReadOnlyList<CompanyComparisonDto>> GetCompanyComparisonAsync(AnalyticsFilterDto filter, CancellationToken ct = default)
    {
        var overview = await GetPublicOverviewAsync(filter, ct);
        return overview.CompanyLeaderboard;
    }

    private static IQueryable<Domain.Entities.Complaint> ApplyFilters(IQueryable<Domain.Entities.Complaint> query, AnalyticsFilterDto filter)
    {
        if (filter.FromDateUtc.HasValue)
            query = query.Where(c => c.CreatedAtUtc >= filter.FromDateUtc.Value);
        if (filter.ToDateUtc.HasValue)
            query = query.Where(c => c.CreatedAtUtc <= filter.ToDateUtc.Value);
        if (filter.CategoryId.HasValue)
            query = query.Where(c => c.CategoryId == filter.CategoryId.Value);
        return query;
    }

    private static List<MonthlyTrendPointDto> BuildMonthlyTrends(List<Domain.Entities.Complaint> complaints, int months)
    {
        var count = Math.Clamp(months, 3, 12);
        var now = DateTime.UtcNow;
        var startMonth = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-(count - 1));
        var result = new List<MonthlyTrendPointDto>();

        for (int i = 0; i < count; i++)
        {
            var m = startMonth.AddMonths(i);
            var nextM = m.AddMonths(1);
            var bucket = complaints.Where(c => c.CreatedAtUtc >= m && c.CreatedAtUtc < nextM).ToList();
            var resolved = bucket.Where(c => c.Status is ComplaintStatus.Resolved or ComplaintStatus.Closed).ToList();

            result.Add(new MonthlyTrendPointDto
            {
                MonthLabel = m.ToString("MMM yyyy"),
                Year = m.Year,
                Month = m.Month,
                TotalFiled = bucket.Count,
                ResolvedCount = resolved.Count,
                EscalatedCount = bucket.Count(c => c.EscalationLevel != EscalationLevel.None || c.Status == ComplaintStatus.Escalated),
                AverageResolutionHours = resolved.Count == 0
                    ? 0
                    : Math.Round(resolved.Average(c => Math.Max(0.5, ((c.ResolvedAtUtc ?? c.UpdatedAtUtc) - c.CreatedAtUtc).TotalHours)), 1)
            });
        }

        return result;
    }
}
