using ConsumerComplaint.Application.Common;
using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Application.Interfaces;
using ConsumerComplaint.Domain.Common;
using ConsumerComplaint.Domain.Entities;
using ConsumerComplaint.Domain.Enums;
using ConsumerComplaint.Domain.Exceptions;
using ConsumerComplaint.Infrastructure.Identity;
using ConsumerComplaint.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ConsumerComplaint.Infrastructure.Services;

public class ComplaintService : IComplaintService
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IFileStorageService _fileStorage;
    private readonly INotificationService _notifications;
    private readonly IAuditService _audit;

    public ComplaintService(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        IFileStorageService fileStorage,
        INotificationService notifications,
        IAuditService audit)
    {
        _db = db;
        _userManager = userManager;
        _fileStorage = fileStorage;
        _notifications = notifications;
        _audit = audit;
    }

    public async Task<ComplaintDetailDto> CreateComplaintAsync(
        string consumerUserId,
        CreateComplaintDto dto,
        IReadOnlyList<FileUploadRequest>? attachments = null,
        CancellationToken ct = default)
    {
        var consumer = await _db.ConsumerProfiles
            .FirstOrDefaultAsync(c => c.UserId == consumerUserId, ct)
            ?? throw new NotFoundException("ConsumerProfile", consumerUserId);

        var company = await _db.Companies
            .FirstOrDefaultAsync(c => c.Id == dto.CompanyId && c.IsActive, ct)
            ?? throw new NotFoundException("Company", dto.CompanyId);

        var product = await _db.Products
            .FirstOrDefaultAsync(p => p.Id == dto.ProductId && p.CompanyId == dto.CompanyId && p.IsActive, ct)
            ?? throw new DomainException("Selected product does not belong to the chosen company or is inactive.");

        var category = await _db.ComplaintCategories
            .FirstOrDefaultAsync(c => c.Id == dto.CategoryId && c.IsActive, ct)
            ?? throw new NotFoundException("ComplaintCategory", dto.CategoryId);

        if (dto.SubcategoryId.HasValue)
        {
            var subExists = await _db.ComplaintCategories.AnyAsync(
                c => c.Id == dto.SubcategoryId.Value && c.ParentCategoryId == dto.CategoryId && c.IsActive, ct);
            if (!subExists)
                throw new DomainException("Invalid subcategory for the selected category.");
        }

        // Resolve SLA policy hours
        var slaPolicy = await _db.SLAPolicies.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Priority == dto.Priority && s.IsActive, ct);
        var slaHours = slaPolicy?.ResolutionHours ?? dto.Priority switch
        {
            ComplaintPriority.Critical => 24,
            ComplaintPriority.High => 48,
            ComplaintPriority.Medium => 72,
            _ => 120
        };

        var leadRep = await _db.CompanyRepresentatives
            .Where(r => r.CompanyId == company.Id && r.IsActive)
            .OrderByDescending(r => r.IsLeadRepresentative)
            .ThenBy(r => r.Id)
            .FirstOrDefaultAsync(ct);

        var duplicateId = await DetectPotentialDuplicateAsync(consumer.Id, company.Id, product.Id, dto.Title, ct);

        var now = DateTime.UtcNow;
        var referenceNumber = await GenerateUniqueReferenceNumberAsync(now, ct);

        var storedFiles = new List<StoredFileResult>();
        try
        {
            if (attachments is { Count: > 0 })
            {
                if (attachments.Count > 5)
                    throw new DomainException("A maximum of 5 files can be uploaded at submission.");

                foreach (var file in attachments)
                {
                    storedFiles.Add(await _fileStorage.SaveFileAsync(file, ct));
                }
            }

            var complaint = new Complaint
            {
                ReferenceNumber = referenceNumber,
                ConsumerId = consumer.Id,
                CompanyId = company.Id,
                ProductId = product.Id,
                CategoryId = category.Id,
                SubcategoryId = dto.SubcategoryId,
                AssignedRepresentativeId = leadRep?.Id,
                Title = dto.Title.Trim(),
                Description = dto.Description.Trim(),
                Priority = dto.Priority,
                Status = ComplaintStatus.Submitted,
                PurchaseDate = DateTime.SpecifyKind(dto.PurchaseDate, DateTimeKind.Utc),
                PurchaseAmount = dto.PurchaseAmount,
                InvoiceNumber = dto.InvoiceNumber?.Trim(),
                SlaDeadlineUtc = now.AddHours(slaHours),
                EscalationLevel = EscalationLevel.None,
                DeviceModel = dto.DeviceModel?.Trim(),
                BatchLotNumber = dto.BatchLotNumber?.Trim(),
                ManufacturerName = dto.ManufacturerName?.Trim(),
                IncidentSeverity = dto.IncidentSeverity,
                PossibleDuplicateOfId = duplicateId
            };

            complaint.StatusHistory.Add(new ComplaintStatusHistory
            {
                FromStatus = null,
                ToStatus = ComplaintStatus.Submitted,
                ChangedByUserId = consumerUserId,
                ActorName = consumer.FullName,
                ActorRole = UserRoles.Consumer,
                Comments = "Complaint submitted by consumer.",
                ChangedAtUtc = now
            });

            foreach (var sf in storedFiles)
            {
                complaint.Attachments.Add(new ComplaintAttachment
                {
                    UploadedByUserId = consumerUserId,
                    UploadedByName = consumer.FullName,
                    OriginalFileName = sf.OriginalFileName,
                    StoredFileName = sf.StoredFileName,
                    ContentType = sf.ContentType,
                    FileSizeBytes = sf.FileSizeBytes,
                    AttachmentType = AttachmentType.Evidence,
                    IsInternalOnly = false
                });
            }

            // Use transaction only when relational provider supports it (InMemory skips transactions)
            var useTransaction = _db.Database.IsRelational();
            await using var tx = useTransaction ? await _db.Database.BeginTransactionAsync(ct) : null;

            _db.Complaints.Add(complaint);
            await _db.SaveChangesAsync(ct);

            await _notifications.CreateNotificationAsync(
                consumerUserId,
                $"Complaint Submitted ({referenceNumber})",
                $"Your complaint '{complaint.Title}' against {company.Name} has been registered. SLA deadline: {complaint.SlaDeadlineUtc:yyyy-MM-dd HH:mm} UTC.",
                NotificationType.ComplaintSubmitted,
                complaint.Id,
                $"/Complaints/Details/{complaint.Id}",
                ct: ct);

            if (leadRep is not null)
            {
                await _notifications.CreateNotificationAsync(
                    leadRep.UserId,
                    $"New Complaint Assigned ({referenceNumber})",
                    $"A {complaint.Priority} priority complaint was submitted for {product.Name}.",
                    NotificationType.ComplaintSubmitted,
                    complaint.Id,
                    $"/Company/ComplaintDetails/{complaint.Id}",
                    ct: ct);
            }

            await _audit.LogAsync(
                consumerUserId,
                consumer.Email,
                UserRoles.Consumer,
                "ComplaintCreated",
                nameof(Complaint),
                complaint.Id.ToString(),
                $"Created complaint {referenceNumber} for {company.Name} ({product.Name}).",
                ct: ct);

            if (tx is not null)
                await tx.CommitAsync(ct);

            return await GetComplaintByIdAsync(complaint.Id, consumerUserId, [UserRoles.Consumer], ct);
        }
        catch
        {
            foreach (var sf in storedFiles)
                await _fileStorage.DeleteIfExistsAsync(sf.StoredFileName, ct);
            throw;
        }
    }

    public async Task<int?> DetectPotentialDuplicateAsync(int consumerId, int companyId, int productId, string title, CancellationToken ct = default)
    {
        var normalized = title.Trim().ToLowerInvariant();
        var recentCutoff = DateTime.UtcNow.AddDays(-14);

        var candidates = await _db.Complaints
            .AsNoTracking()
            .Where(c => c.ConsumerId == consumerId
                        && c.CompanyId == companyId
                        && c.ProductId == productId
                        && c.CreatedAtUtc >= recentCutoff
                        && c.Status != ComplaintStatus.Closed)
            .OrderByDescending(c => c.CreatedAtUtc)
            .Select(c => new { c.Id, c.Title })
            .Take(10)
            .ToListAsync(ct);

        var tokens = Tokenize(normalized);
        foreach (var candidate in candidates)
        {
            var candidateTokens = Tokenize(candidate.Title.ToLowerInvariant());
            if (tokens.Count == 0 || candidateTokens.Count == 0) continue;

            var intersection = tokens.Intersect(candidateTokens).Count();
            var union = tokens.Union(candidateTokens).Count();
            if (union > 0 && (double)intersection / union >= 0.55)
                return candidate.Id;
        }

        return null;
    }

    private static HashSet<string> Tokenize(string input)
    {
        return input.Split([' ', ',', '.', '-', '_', ':', ';', '/', '!'], StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length > 2)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public async Task<ComplaintDetailDto> GetComplaintByIdAsync(
        int id,
        string currentUserId,
        IReadOnlyList<string> roles,
        CancellationToken ct = default)
    {
        var complaint = await _db.Complaints
            .AsNoTracking()
            .Include(c => c.Consumer)
            .Include(c => c.Company)
            .Include(c => c.Product)
            .Include(c => c.Category)
            .Include(c => c.Subcategory)
            .Include(c => c.AssignedRepresentative)
            .Include(c => c.PossibleDuplicateOf)
            .Include(c => c.Attachments)
            .Include(c => c.Messages)
            .Include(c => c.StatusHistory)
            .Include(c => c.Escalations)
            .Include(c => c.CorrectiveActions).ThenInclude(ca => ca.RecordedByRepresentative)
            .Include(c => c.Feedback)
            .FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException(nameof(Complaint), id);

        var isAdmin = roles.Contains(UserRoles.Admin);
        var isRep = roles.Contains(UserRoles.CompanyRepresentative);
        var isConsumer = roles.Contains(UserRoles.Consumer);

        if (!isAdmin)
        {
            if (isRep)
            {
                var rep = await _db.CompanyRepresentatives.AsNoTracking()
                    .FirstOrDefaultAsync(r => r.UserId == currentUserId && r.IsActive, ct);
                if (rep is null || rep.CompanyId != complaint.CompanyId)
                    throw new UnauthorizedDomainException("You are not authorized to access complaints for another company.");
            }
            else if (isConsumer)
            {
                if (complaint.Consumer.UserId != currentUserId)
                    throw new UnauthorizedDomainException("You are not authorized to access another consumer's complaint.");
            }
            else
            {
                throw new UnauthorizedDomainException("Unauthorized role.");
            }
        }

        // CRITICAL SECURITY RULE: Never expose internal company notes or internal attachments to consumers
        var canViewInternal = isAdmin || isRep;

        var primaryRole = isAdmin ? UserRoles.Admin : isRep ? UserRoles.CompanyRepresentative : UserRoles.Consumer;
        var allowedNext = ComplaintWorkflowRules.GetAllowedNextStatuses(complaint.Status)
            .Where(s => ComplaintWorkflowRules.IsRoleAuthorizedForTransition(primaryRole, s))
            .ToList();

        return new ComplaintDetailDto
        {
            Id = complaint.Id,
            ReferenceNumber = complaint.ReferenceNumber,
            Title = complaint.Title,
            Description = complaint.Description,
            ConsumerId = complaint.ConsumerId,
            ConsumerName = complaint.Consumer.FullName,
            ConsumerEmail = complaint.Consumer.Email,
            CompanyId = complaint.CompanyId,
            CompanyName = complaint.Company.Name,
            ProductId = complaint.ProductId,
            ProductName = complaint.Product.Name,
            ProductSku = complaint.Product.SkuOrModel,
            CategoryId = complaint.CategoryId,
            CategoryName = complaint.Category.Name,
            IsMedTechCategory = complaint.Category.IsMedTechCategory || complaint.Product.IsMedicalDevice,
            SubcategoryName = complaint.Subcategory?.Name,
            Priority = complaint.Priority,
            Status = complaint.Status,
            EscalationLevel = complaint.EscalationLevel,
            PurchaseDate = complaint.PurchaseDate,
            PurchaseAmount = complaint.PurchaseAmount,
            InvoiceNumber = complaint.InvoiceNumber,
            CreatedAtUtc = complaint.CreatedAtUtc,
            UpdatedAtUtc = complaint.UpdatedAtUtc,
            SlaDeadlineUtc = complaint.SlaDeadlineUtc,
            SlaWarningSent = complaint.SlaWarningSent,
            AssignedRepresentativeName = complaint.AssignedRepresentative?.FullName,
            AssignedAdminUserId = complaint.AssignedAdminUserId,
            ResolutionSummary = complaint.ResolutionSummary,
            ResolvedAtUtc = complaint.ResolvedAtUtc,
            ClosedAtUtc = complaint.ClosedAtUtc,
            ReopenCount = complaint.ReopenCount,
            DeviceModel = complaint.DeviceModel,
            BatchLotNumber = complaint.BatchLotNumber,
            ManufacturerName = complaint.ManufacturerName,
            IncidentSeverity = complaint.IncidentSeverity,
            PossibleDuplicateOfId = complaint.PossibleDuplicateOfId,
            PossibleDuplicateReference = complaint.PossibleDuplicateOf?.ReferenceNumber,
            Attachments = complaint.Attachments
                .Where(a => canViewInternal || !a.IsInternalOnly)
                .OrderByDescending(a => a.CreatedAtUtc)
                .Select(a => new ComplaintAttachmentDto
                {
                    Id = a.Id,
                    OriginalFileName = a.OriginalFileName,
                    ContentType = a.ContentType,
                    FileSizeBytes = a.FileSizeBytes,
                    AttachmentType = a.AttachmentType,
                    IsInternalOnly = a.IsInternalOnly,
                    UploadedByName = a.UploadedByName,
                    CreatedAtUtc = a.CreatedAtUtc
                }).ToList(),
            Messages = complaint.Messages
                .Where(m => canViewInternal || !m.IsInternalNote)
                .OrderBy(m => m.CreatedAtUtc)
                .Select(m => new ComplaintMessageDto
                {
                    Id = m.Id,
                    SenderName = m.SenderName,
                    SenderRole = m.SenderRole,
                    MessageText = m.MessageText,
                    IsInternalNote = m.IsInternalNote,
                    CreatedAtUtc = m.CreatedAtUtc
                }).ToList(),
            Timeline = complaint.StatusHistory
                .OrderBy(h => h.ChangedAtUtc)
                .Select(h => new ComplaintStatusHistoryDto
                {
                    FromStatus = h.FromStatus,
                    ToStatus = h.ToStatus,
                    ActorName = h.ActorName,
                    ActorRole = h.ActorRole,
                    Comments = h.Comments,
                    ChangedAtUtc = h.ChangedAtUtc
                }).ToList(),
            Escalations = complaint.Escalations
                .OrderByDescending(e => e.EscalatedAtUtc)
                .Select(e => new EscalationHistoryDto
                {
                    FromLevel = e.FromLevel,
                    ToLevel = e.ToLevel,
                    Reason = e.Reason,
                    IsAutomatic = e.IsAutomatic,
                    NotifiedRoles = e.NotifiedRoles,
                    EscalatedAtUtc = e.EscalatedAtUtc
                }).ToList(),
            CorrectiveActions = canViewInternal
                ? complaint.CorrectiveActions
                    .OrderByDescending(ca => ca.CreatedAtUtc)
                    .Select(ca => new CorrectiveActionDto
                    {
                        Id = ca.Id,
                        RecordedByName = ca.RecordedByRepresentative.FullName,
                        RootCauseAnalysis = ca.RootCauseAnalysis,
                        ActionPlan = ca.ActionPlan,
                        PreventiveMeasures = ca.PreventiveMeasures,
                        TargetCompletionUtc = ca.TargetCompletionUtc,
                        IsCompleted = ca.IsCompleted,
                        CreatedAtUtc = ca.CreatedAtUtc
                    }).ToList()
                : Array.Empty<CorrectiveActionDto>(),
            Feedback = complaint.Feedback is null ? null : new ComplaintFeedbackDto
            {
                Rating = complaint.Feedback.Rating,
                ResponseSpeedRating = complaint.Feedback.ResponseSpeedRating,
                Comments = complaint.Feedback.Comments,
                WouldRecommend = complaint.Feedback.WouldRecommend,
                CreatedAtUtc = complaint.Feedback.CreatedAtUtc
            },
            AllowedNextStatuses = allowedNext
        };
    }

    public async Task<PublicComplaintTrackingDto?> TrackByReferenceAsync(string referenceNumber, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(referenceNumber)) return null;
        var cleanRef = referenceNumber.Trim().ToUpperInvariant();

        var c = await _db.Complaints
            .AsNoTracking()
            .Include(x => x.Company)
            .Include(x => x.Category)
            .Include(x => x.StatusHistory)
            .FirstOrDefaultAsync(x => x.ReferenceNumber == cleanRef, ct);

        if (c is null) return null;

        return new PublicComplaintTrackingDto
        {
            ReferenceNumber = c.ReferenceNumber,
            Title = c.Title,
            CompanyName = c.Company.Name,
            CategoryName = c.Category.Name,
            Priority = c.Priority,
            Status = c.Status,
            EscalationLevel = c.EscalationLevel,
            CreatedAtUtc = c.CreatedAtUtc,
            SlaDeadlineUtc = c.SlaDeadlineUtc,
            ResolvedAtUtc = c.ResolvedAtUtc,
            Timeline = c.StatusHistory
                .OrderBy(h => h.ChangedAtUtc)
                .Select(h => new ComplaintStatusHistoryDto
                {
                    FromStatus = h.FromStatus,
                    ToStatus = h.ToStatus,
                    ActorName = h.ActorRole == UserRoles.Consumer ? "Consumer" : h.ActorName, // Protect consumer PII publicly
                    ActorRole = h.ActorRole,
                    Comments = h.Comments,
                    ChangedAtUtc = h.ChangedAtUtc
                }).ToList()
        };
    }

    public async Task<PagedResult<ComplaintSummaryDto>> GetConsumerComplaintsAsync(string consumerUserId, ComplaintFilterDto filter, CancellationToken ct = default)
    {
        var consumer = await _db.ConsumerProfiles.AsNoTracking()
            .FirstOrDefaultAsync(c => c.UserId == consumerUserId, ct);
        if (consumer is null)
            return new PagedResult<ComplaintSummaryDto> { Page = filter.Page, PageSize = filter.PageSize };

        var query = _db.Complaints.AsNoTracking().Where(c => c.ConsumerId == consumer.Id);
        return await ExecuteFilteredQueryAsync(query, filter, ct);
    }

    public async Task<PagedResult<ComplaintSummaryDto>> GetComplaintsAsync(
        ComplaintFilterDto filter,
        string currentUserId,
        IReadOnlyList<string> roles,
        CancellationToken ct = default)
    {
        var query = _db.Complaints.AsNoTracking().AsQueryable();

        if (!roles.Contains(UserRoles.Admin))
        {
            if (roles.Contains(UserRoles.CompanyRepresentative))
            {
                var rep = await _db.CompanyRepresentatives.AsNoTracking()
                    .FirstOrDefaultAsync(r => r.UserId == currentUserId && r.IsActive, ct)
                    ?? throw new UnauthorizedDomainException("Company representative profile not found.");

                query = query.Where(c => c.CompanyId == rep.CompanyId);
            }
            else if (roles.Contains(UserRoles.Consumer))
            {
                var consumer = await _db.ConsumerProfiles.AsNoTracking()
                    .FirstOrDefaultAsync(c => c.UserId == currentUserId, ct)
                    ?? throw new UnauthorizedDomainException("Consumer profile not found.");

                query = query.Where(c => c.ConsumerId == consumer.Id);
            }
            else
            {
                throw new UnauthorizedDomainException("Access denied.");
            }
        }

        return await ExecuteFilteredQueryAsync(query, filter, ct);
    }

    private static async Task<PagedResult<ComplaintSummaryDto>> ExecuteFilteredQueryAsync(
        IQueryable<Complaint> query,
        ComplaintFilterDto filter,
        CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(c =>
                c.ReferenceNumber.Contains(term) ||
                c.Title.Contains(term) ||
                c.Product.Name.Contains(term) ||
                c.Company.Name.Contains(term));
        }

        if (filter.Status.HasValue)
            query = query.Where(c => c.Status == filter.Status.Value);

        if (filter.Priority.HasValue)
            query = query.Where(c => c.Priority == filter.Priority.Value);

        if (filter.CategoryId.HasValue)
            query = query.Where(c => c.CategoryId == filter.CategoryId.Value);

        if (filter.CompanyId.HasValue)
            query = query.Where(c => c.CompanyId == filter.CompanyId.Value);

        if (filter.OverdueOnly == true)
        {
            var now = DateTime.UtcNow;
            query = query.Where(c =>
                c.Status != ComplaintStatus.Resolved &&
                c.Status != ComplaintStatus.Closed &&
                c.Status != ComplaintStatus.Rejected &&
                c.SlaDeadlineUtc < now);
        }

        if (filter.EscalatedOnly == true)
            query = query.Where(c => c.EscalationLevel != EscalationLevel.None || c.Status == ComplaintStatus.Escalated);

        if (filter.FromDateUtc.HasValue)
            query = query.Where(c => c.CreatedAtUtc >= filter.FromDateUtc.Value);

        if (filter.ToDateUtc.HasValue)
            query = query.Where(c => c.CreatedAtUtc <= filter.ToDateUtc.Value);

        var totalCount = await query.CountAsync(ct);

        query = (filter.SortBy?.ToLowerInvariant(), filter.SortDescending) switch
        {
            ("sladeadlineutc", false) => query.OrderBy(c => c.SlaDeadlineUtc),
            ("sladeadlineutc", true) => query.OrderByDescending(c => c.SlaDeadlineUtc),
            ("priority", false) => query.OrderBy(c => c.Priority),
            ("priority", true) => query.OrderByDescending(c => c.Priority),
            ("createdatutc", false) => query.OrderBy(c => c.CreatedAtUtc),
            _ => query.OrderByDescending(c => c.CreatedAtUtc)
        };

        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);

        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new ComplaintSummaryDto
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
                AssignedRepresentativeName = c.AssignedRepresentative != null ? c.AssignedRepresentative.FullName : null
            })
            .ToListAsync(ct);

        return new PagedResult<ComplaintSummaryDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<ComplaintDetailDto> UpdateStatusAsync(
        int complaintId,
        string actorUserId,
        IReadOnlyList<string> roles,
        UpdateComplaintStatusDto dto,
        CancellationToken ct = default)
    {
        var complaint = await LoadAuthorizedComplaintForMutationAsync(complaintId, actorUserId, roles, ct);
        var primaryRole = ResolvePrimaryRole(roles);

        if (!ComplaintWorkflowRules.IsTransitionAllowed(complaint.Status, dto.NewStatus))
            throw new InvalidStatusTransitionException(complaint.Status.ToString(), dto.NewStatus.ToString());

        if (!ComplaintWorkflowRules.IsRoleAuthorizedForTransition(primaryRole, dto.NewStatus))
            throw new UnauthorizedDomainException($"Role '{primaryRole}' cannot transition complaint to '{dto.NewStatus}'.");

        var actor = await _userManager.FindByIdAsync(actorUserId);
        var actorName = actor?.FullName ?? actor?.Email ?? "System User";
        var now = DateTime.UtcNow;
        var previousStatus = complaint.Status;

        complaint.Status = dto.NewStatus;
        if (!string.IsNullOrWhiteSpace(dto.ResolutionSummary))
            complaint.ResolutionSummary = dto.ResolutionSummary.Trim();

        if (dto.NewStatus == ComplaintStatus.Resolved)
            complaint.ResolvedAtUtc ??= now;

        if (dto.NewStatus == ComplaintStatus.Closed)
            complaint.ClosedAtUtc ??= now;

        if (dto.NewStatus == ComplaintStatus.Reopened)
            complaint.ReopenCount++;

        complaint.StatusHistory.Add(new ComplaintStatusHistory
        {
            FromStatus = previousStatus,
            ToStatus = dto.NewStatus,
            ChangedByUserId = actorUserId,
            ActorName = actorName,
            ActorRole = primaryRole,
            Comments = dto.Comments?.Trim(),
            ChangedAtUtc = now
        });

        await _db.SaveChangesAsync(ct);

        // Notify consumer on key milestones
        var notifType = dto.NewStatus switch
        {
            ComplaintStatus.Acknowledged => NotificationType.ComplaintAcknowledged,
            ComplaintStatus.AdditionalInformationRequired => NotificationType.InfoRequested,
            ComplaintStatus.Resolved or ComplaintStatus.ResolutionProposed => NotificationType.ComplaintResolved,
            ComplaintStatus.Escalated => NotificationType.ComplaintEscalated,
            ComplaintStatus.Reopened => NotificationType.ComplaintReopened,
            _ => NotificationType.ResponseReceived
        };

        await _notifications.CreateNotificationAsync(
            complaint.Consumer.UserId,
            $"Status Updated: {dto.NewStatus} ({complaint.ReferenceNumber})",
            $"Complaint '{complaint.Title}' moved from {previousStatus} to {dto.NewStatus}. {dto.Comments}",
            notifType,
            complaint.Id,
            $"/Complaints/Details/{complaint.Id}",
            ct: ct);

        await _audit.LogAsync(
            actorUserId,
            actor?.Email,
            primaryRole,
            "ComplaintStatusChanged",
            nameof(Complaint),
            complaint.Id.ToString(),
            $"{complaint.ReferenceNumber}: {previousStatus} -> {dto.NewStatus}.",
            ct: ct);

        return await GetComplaintByIdAsync(complaint.Id, actorUserId, roles, ct);
    }

    public async Task<ComplaintDetailDto> ResolveComplaintAsync(
        int complaintId,
        string actorUserId,
        IReadOnlyList<string> roles,
        ResolveComplaintDto dto,
        CancellationToken ct = default)
    {
        if (!roles.Contains(UserRoles.CompanyRepresentative) && !roles.Contains(UserRoles.Admin))
            throw new UnauthorizedDomainException("Only company representatives or administrators can submit resolutions.");

        var complaint = await LoadAuthorizedComplaintForMutationAsync(complaintId, actorUserId, roles, ct);
        var targetStatus = dto.MarkFinalResolved ? ComplaintStatus.Resolved : ComplaintStatus.ResolutionProposed;

        if (!ComplaintWorkflowRules.IsTransitionAllowed(complaint.Status, targetStatus))
            throw new InvalidStatusTransitionException(complaint.Status.ToString(), targetStatus.ToString());

        var actor = await _userManager.FindByIdAsync(actorUserId);
        var primaryRole = ResolvePrimaryRole(roles);
        var now = DateTime.UtcNow;
        var prevStatus = complaint.Status;

        complaint.Status = targetStatus;
        complaint.ResolutionSummary = dto.ResolutionSummary.Trim();
        if (targetStatus == ComplaintStatus.Resolved)
            complaint.ResolvedAtUtc = now;

        complaint.StatusHistory.Add(new ComplaintStatusHistory
        {
            FromStatus = prevStatus,
            ToStatus = targetStatus,
            ChangedByUserId = actorUserId,
            ActorName = actor?.FullName ?? "Representative",
            ActorRole = primaryRole,
            Comments = dto.ResolutionSummary.Trim(),
            ChangedAtUtc = now
        });

        if (!string.IsNullOrWhiteSpace(dto.RootCauseAnalysis) && !string.IsNullOrWhiteSpace(dto.ActionPlan))
        {
            var rep = await _db.CompanyRepresentatives.FirstOrDefaultAsync(r => r.UserId == actorUserId, ct);
            if (rep is not null)
            {
                complaint.CorrectiveActions.Add(new CorrectiveAction
                {
                    RecordedByRepresentativeId = rep.Id,
                    RootCauseAnalysis = dto.RootCauseAnalysis.Trim(),
                    ActionPlan = dto.ActionPlan.Trim(),
                    PreventiveMeasures = dto.PreventiveMeasures?.Trim(),
                    IsCompleted = dto.MarkFinalResolved,
                    CompletedAtUtc = dto.MarkFinalResolved ? now : null
                });
            }
        }

        await _db.SaveChangesAsync(ct);

        await _notifications.CreateNotificationAsync(
            complaint.Consumer.UserId,
            $"Resolution {(dto.MarkFinalResolved ? "Completed" : "Proposed")} ({complaint.ReferenceNumber})",
            dto.ResolutionSummary.Trim(),
            NotificationType.ComplaintResolved,
            complaint.Id,
            $"/Complaints/Details/{complaint.Id}",
            ct: ct);

        await _audit.LogAsync(
            actorUserId,
            actor?.Email,
            primaryRole,
            "ComplaintResolved",
            nameof(Complaint),
            complaint.Id.ToString(),
            $"Resolution recorded for {complaint.ReferenceNumber} ({targetStatus}).",
            ct: ct);

        return await GetComplaintByIdAsync(complaint.Id, actorUserId, roles, ct);
    }

    public async Task<ComplaintDetailDto> EscalateComplaintAsync(
        int complaintId,
        string actorUserId,
        IReadOnlyList<string> roles,
        EscalateComplaintDto dto,
        CancellationToken ct = default)
    {
        var complaint = await LoadAuthorizedComplaintForMutationAsync(complaintId, actorUserId, roles, ct);

        if (ComplaintStatusExtensions.IsClosedOrResolved(complaint.Status) && complaint.Status != ComplaintStatus.Rejected)
            throw new DomainException("Resolved or closed complaints cannot be escalated; please reopen if unresolved.");

        var actor = await _userManager.FindByIdAsync(actorUserId);
        var primaryRole = ResolvePrimaryRole(roles);
        var now = DateTime.UtcNow;

        var prevLevel = complaint.EscalationLevel;
        var nextLevel = prevLevel switch
        {
            EscalationLevel.None => EscalationLevel.Level1_Representative,
            EscalationLevel.Level1_Representative => EscalationLevel.Level2_SeniorManager,
            _ => EscalationLevel.Level3_PlatformAdmin
        };

        var prevStatus = complaint.Status;
        if (complaint.Status != ComplaintStatus.Escalated && ComplaintWorkflowRules.IsTransitionAllowed(complaint.Status, ComplaintStatus.Escalated))
        {
            complaint.Status = ComplaintStatus.Escalated;
            complaint.StatusHistory.Add(new ComplaintStatusHistory
            {
                FromStatus = prevStatus,
                ToStatus = ComplaintStatus.Escalated,
                ChangedByUserId = actorUserId,
                ActorName = actor?.FullName ?? primaryRole,
                ActorRole = primaryRole,
                Comments = $"Escalated to {nextLevel}: {dto.Reason.Trim()}",
                ChangedAtUtc = now
            });
        }

        complaint.EscalationLevel = nextLevel;
        complaint.LastEscalatedAtUtc = now;

        complaint.Escalations.Add(new EscalationHistory
        {
            FromLevel = prevLevel,
            ToLevel = nextLevel,
            Reason = dto.Reason.Trim(),
            IsAutomatic = false,
            TriggeredByUserId = actorUserId,
            NotifiedRoles = $"{UserRoles.CompanyRepresentative},{UserRoles.Admin}",
            EscalatedAtUtc = now
        });

        await _db.SaveChangesAsync(ct);

        if (complaint.AssignedRepresentative is not null)
        {
            await _notifications.CreateNotificationAsync(
                complaint.AssignedRepresentative.UserId,
                $"Manual Escalation: {complaint.ReferenceNumber}",
                $"Escalated to {nextLevel}. Reason: {dto.Reason.Trim()}",
                NotificationType.ComplaintEscalated,
                complaint.Id,
                $"/Company/ComplaintDetails/{complaint.Id}",
                ct: ct);
        }

        var admins = await _userManager.GetUsersInRoleAsync(UserRoles.Admin);
        foreach (var admin in admins)
        {
            await _notifications.CreateNotificationAsync(
                admin.Id,
                $"Complaint Escalated ({complaint.ReferenceNumber})",
                $"Escalated to {nextLevel} by {primaryRole}. Reason: {dto.Reason.Trim()}",
                NotificationType.ComplaintEscalated,
                complaint.Id,
                $"/Admin/ComplaintDetails/{complaint.Id}",
                ct: ct);
        }

        await _audit.LogAsync(
            actorUserId,
            actor?.Email,
            primaryRole,
            "ComplaintEscalatedManually",
            nameof(Complaint),
            complaint.Id.ToString(),
            $"{complaint.ReferenceNumber} escalated {prevLevel} -> {nextLevel}.",
            ct: ct);

        return await GetComplaintByIdAsync(complaint.Id, actorUserId, roles, ct);
    }

    public async Task<ComplaintDetailDto> ReopenComplaintAsync(
        int complaintId,
        string consumerUserId,
        ReopenComplaintDto dto,
        CancellationToken ct = default)
    {
        var complaint = await LoadAuthorizedComplaintForMutationAsync(complaintId, consumerUserId, [UserRoles.Consumer], ct);

        if (complaint.Status is not (ComplaintStatus.Resolved or ComplaintStatus.Closed or ComplaintStatus.Rejected or ComplaintStatus.ResolutionProposed))
            throw new DomainException("Only resolved, closed, proposed, or rejected complaints can be reopened.");

        var prevStatus = complaint.Status;
        var now = DateTime.UtcNow;

        complaint.Status = ComplaintStatus.Reopened;
        complaint.ReopenCount++;
        complaint.ClosedAtUtc = null;
        // Extend SLA window by 48h upon reopen
        complaint.SlaDeadlineUtc = now.AddHours(48);
        complaint.SlaWarningSent = false;

        complaint.StatusHistory.Add(new ComplaintStatusHistory
        {
            FromStatus = prevStatus,
            ToStatus = ComplaintStatus.Reopened,
            ChangedByUserId = consumerUserId,
            ActorName = complaint.Consumer.FullName,
            ActorRole = UserRoles.Consumer,
            Comments = $"Reopened by consumer: {dto.Reason.Trim()}",
            ChangedAtUtc = now
        });

        await _db.SaveChangesAsync(ct);

        if (complaint.AssignedRepresentative is not null)
        {
            await _notifications.CreateNotificationAsync(
                complaint.AssignedRepresentative.UserId,
                $"Complaint Reopened ({complaint.ReferenceNumber})",
                $"Consumer reopened complaint: {dto.Reason.Trim()}",
                NotificationType.ComplaintReopened,
                complaint.Id,
                $"/Company/ComplaintDetails/{complaint.Id}",
                ct: ct);
        }

        await _audit.LogAsync(
            consumerUserId,
            complaint.Consumer.Email,
            UserRoles.Consumer,
            "ComplaintReopened",
            nameof(Complaint),
            complaint.Id.ToString(),
            $"{complaint.ReferenceNumber} reopened (count {complaint.ReopenCount}).",
            ct: ct);

        return await GetComplaintByIdAsync(complaint.Id, consumerUserId, [UserRoles.Consumer], ct);
    }

    public async Task<ComplaintMessageDto> AddMessageAsync(
        int complaintId,
        string senderUserId,
        IReadOnlyList<string> roles,
        AddComplaintMessageDto dto,
        CancellationToken ct = default)
    {
        var complaint = await LoadAuthorizedComplaintForMutationAsync(complaintId, senderUserId, roles, ct);
        var primaryRole = ResolvePrimaryRole(roles);

        // Consumers can never post internal company notes
        var isInternal = dto.IsInternalNote && (roles.Contains(UserRoles.CompanyRepresentative) || roles.Contains(UserRoles.Admin));

        var sender = await _userManager.FindByIdAsync(senderUserId);
        var senderName = sender?.FullName ?? sender?.Email ?? primaryRole;

        var msg = new ComplaintMessage
        {
            ComplaintId = complaint.Id,
            SenderUserId = senderUserId,
            SenderName = senderName,
            SenderRole = primaryRole,
            MessageText = dto.MessageText.Trim(),
            IsInternalNote = isInternal
        };

        // If consumer replies while AdditionalInformationRequired, automatically move back to UnderReview
        if (primaryRole == UserRoles.Consumer && complaint.Status == ComplaintStatus.AdditionalInformationRequired)
        {
            complaint.Status = ComplaintStatus.UnderReview;
            complaint.StatusHistory.Add(new ComplaintStatusHistory
            {
                FromStatus = ComplaintStatus.AdditionalInformationRequired,
                ToStatus = ComplaintStatus.UnderReview,
                ChangedByUserId = senderUserId,
                ActorName = senderName,
                ActorRole = primaryRole,
                Comments = "Consumer provided requested follow-up details.",
                ChangedAtUtc = DateTime.UtcNow
            });
        }

        _db.ComplaintMessages.Add(msg);
        await _db.SaveChangesAsync(ct);

        if (!isInternal)
        {
            if (primaryRole == UserRoles.Consumer && complaint.AssignedRepresentative is not null)
            {
                await _notifications.CreateNotificationAsync(
                    complaint.AssignedRepresentative.UserId,
                    $"New Consumer Reply ({complaint.ReferenceNumber})",
                    $"Consumer replied on '{complaint.Title}'.",
                    NotificationType.ResponseReceived,
                    complaint.Id,
                    $"/Company/ComplaintDetails/{complaint.Id}",
                    ct: ct);
            }
            else if (primaryRole != UserRoles.Consumer)
            {
                await _notifications.CreateNotificationAsync(
                    complaint.Consumer.UserId,
                    $"New Response on {complaint.ReferenceNumber}",
                    $"{senderName} ({primaryRole}) sent a message regarding your complaint.",
                    NotificationType.ResponseReceived,
                    complaint.Id,
                    $"/Complaints/Details/{complaint.Id}",
                    ct: ct);
            }
        }

        await _audit.LogAsync(
            senderUserId,
            sender?.Email,
            primaryRole,
            isInternal ? "InternalNoteAdded" : "MessageSent",
            nameof(Complaint),
            complaint.Id.ToString(),
            $"Message added to {complaint.ReferenceNumber} (Internal={isInternal}).",
            ct: ct);

        return new ComplaintMessageDto
        {
            Id = msg.Id,
            SenderName = msg.SenderName,
            SenderRole = msg.SenderRole,
            MessageText = msg.MessageText,
            IsInternalNote = msg.IsInternalNote,
            CreatedAtUtc = msg.CreatedAtUtc
        };
    }

    public async Task<ComplaintAttachmentDto> AddAttachmentAsync(
        int complaintId,
        string uploaderUserId,
        IReadOnlyList<string> roles,
        FileUploadRequest file,
        AttachmentType type,
        bool isInternalOnly,
        CancellationToken ct = default)
    {
        var complaint = await LoadAuthorizedComplaintForMutationAsync(complaintId, uploaderUserId, roles, ct);
        var uploader = await _userManager.FindByIdAsync(uploaderUserId);
        var primaryRole = ResolvePrimaryRole(roles);

        var allowInternal = isInternalOnly && (roles.Contains(UserRoles.CompanyRepresentative) || roles.Contains(UserRoles.Admin));
        var stored = await _fileStorage.SaveFileAsync(file, ct);

        var entity = new ComplaintAttachment
        {
            ComplaintId = complaint.Id,
            UploadedByUserId = uploaderUserId,
            UploadedByName = uploader?.FullName ?? primaryRole,
            OriginalFileName = stored.OriginalFileName,
            StoredFileName = stored.StoredFileName,
            ContentType = stored.ContentType,
            FileSizeBytes = stored.FileSizeBytes,
            AttachmentType = type,
            IsInternalOnly = allowInternal
        };

        _db.ComplaintAttachments.Add(entity);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(
            uploaderUserId,
            uploader?.Email,
            primaryRole,
            "AttachmentUploaded",
            nameof(ComplaintAttachment),
            entity.Id.ToString(),
            $"Uploaded {stored.OriginalFileName} ({type}) on {complaint.ReferenceNumber}.",
            ct: ct);

        return new ComplaintAttachmentDto
        {
            Id = entity.Id,
            OriginalFileName = entity.OriginalFileName,
            ContentType = entity.ContentType,
            FileSizeBytes = entity.FileSizeBytes,
            AttachmentType = entity.AttachmentType,
            IsInternalOnly = entity.IsInternalOnly,
            UploadedByName = entity.UploadedByName,
            CreatedAtUtc = entity.CreatedAtUtc
        };
    }

    public async Task<(Stream Content, string ContentType, string FileName)> DownloadAttachmentAsync(
        int attachmentId,
        string currentUserId,
        IReadOnlyList<string> roles,
        CancellationToken ct = default)
    {
        var attachment = await _db.ComplaintAttachments
            .AsNoTracking()
            .Include(a => a.Complaint).ThenInclude(c => c.Consumer)
            .FirstOrDefaultAsync(a => a.Id == attachmentId, ct)
            ?? throw new NotFoundException(nameof(ComplaintAttachment), attachmentId);

        var isAdmin = roles.Contains(UserRoles.Admin);
        var isRep = roles.Contains(UserRoles.CompanyRepresentative);
        var isConsumer = roles.Contains(UserRoles.Consumer);

        if (!isAdmin)
        {
            if (isRep)
            {
                var rep = await _db.CompanyRepresentatives.AsNoTracking()
                    .FirstOrDefaultAsync(r => r.UserId == currentUserId && r.IsActive, ct);
                if (rep is null || rep.CompanyId != attachment.Complaint.CompanyId)
                    throw new UnauthorizedDomainException("Access denied to attachment.");
            }
            else if (isConsumer)
            {
                if (attachment.Complaint.Consumer.UserId != currentUserId || attachment.IsInternalOnly)
                    throw new UnauthorizedDomainException("Access denied to attachment.");
            }
            else
            {
                throw new UnauthorizedDomainException("Access denied.");
            }
        }

        var stream = await _fileStorage.OpenReadAsync(attachment.StoredFileName, ct);
        return (stream, attachment.ContentType, attachment.OriginalFileName);
    }

    public async Task<ComplaintFeedbackDto> SubmitFeedbackAsync(
        int complaintId,
        string consumerUserId,
        SubmitFeedbackDto dto,
        CancellationToken ct = default)
    {
        var complaint = await LoadAuthorizedComplaintForMutationAsync(complaintId, consumerUserId, [UserRoles.Consumer], ct);

        if (complaint.Status is not (ComplaintStatus.Resolved or ComplaintStatus.Closed or ComplaintStatus.ResolutionProposed))
            throw new DomainException("Feedback can only be submitted once a resolution is proposed or resolved.");

        var existing = await _db.ComplaintFeedbacks.FirstOrDefaultAsync(f => f.ComplaintId == complaint.Id, ct);
        if (existing is not null)
            throw new DomainException("Feedback has already been submitted for this complaint.");

        var feedback = new ComplaintFeedback
        {
            ComplaintId = complaint.Id,
            ConsumerId = complaint.ConsumerId,
            Rating = dto.Rating,
            ResponseSpeedRating = dto.ResponseSpeedRating,
            Comments = dto.Comments?.Trim(),
            WouldRecommend = dto.WouldRecommend
        };

        _db.ComplaintFeedbacks.Add(feedback);

        // Automatically close complaint if consumer submits feedback while Resolved or ResolutionProposed
        if (complaint.Status is ComplaintStatus.Resolved or ComplaintStatus.ResolutionProposed)
        {
            var prev = complaint.Status;
            complaint.Status = ComplaintStatus.Closed;
            complaint.ClosedAtUtc = DateTime.UtcNow;
            complaint.ResolvedAtUtc ??= DateTime.UtcNow;
            complaint.StatusHistory.Add(new ComplaintStatusHistory
            {
                FromStatus = prev,
                ToStatus = ComplaintStatus.Closed,
                ChangedByUserId = consumerUserId,
                ActorName = complaint.Consumer.FullName,
                ActorRole = UserRoles.Consumer,
                Comments = $"Consumer submitted resolution feedback ({dto.Rating}/5) and closed the complaint.",
                ChangedAtUtc = DateTime.UtcNow
            });
        }

        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(
            consumerUserId,
            complaint.Consumer.Email,
            UserRoles.Consumer,
            "FeedbackSubmitted",
            nameof(ComplaintFeedback),
            feedback.Id.ToString(),
            $"Submitted {dto.Rating}/5 feedback for {complaint.ReferenceNumber}.",
            ct: ct);

        return new ComplaintFeedbackDto
        {
            Rating = feedback.Rating,
            ResponseSpeedRating = feedback.ResponseSpeedRating,
            Comments = feedback.Comments,
            WouldRecommend = feedback.WouldRecommend,
            CreatedAtUtc = feedback.CreatedAtUtc
        };
    }

    private async Task<Complaint> LoadAuthorizedComplaintForMutationAsync(
        int complaintId,
        string currentUserId,
        IReadOnlyList<string> roles,
        CancellationToken ct)
    {
        var complaint = await _db.Complaints
            .Include(c => c.Consumer)
            .Include(c => c.AssignedRepresentative)
            .FirstOrDefaultAsync(c => c.Id == complaintId, ct)
            ?? throw new NotFoundException(nameof(Complaint), complaintId);

        if (roles.Contains(UserRoles.Admin))
            return complaint;

        if (roles.Contains(UserRoles.CompanyRepresentative))
        {
            var rep = await _db.CompanyRepresentatives.AsNoTracking()
                .FirstOrDefaultAsync(r => r.UserId == currentUserId && r.IsActive, ct);
            if (rep is null || rep.CompanyId != complaint.CompanyId)
                throw new UnauthorizedDomainException("You cannot modify complaints belonging to another company.");
            return complaint;
        }

        if (roles.Contains(UserRoles.Consumer))
        {
            if (complaint.Consumer.UserId != currentUserId)
                throw new UnauthorizedDomainException("You cannot modify another consumer's complaint.");
            return complaint;
        }

        throw new UnauthorizedDomainException("Unauthorized role.");
    }

    private static string ResolvePrimaryRole(IReadOnlyList<string> roles)
    {
        if (roles.Contains(UserRoles.Admin)) return UserRoles.Admin;
        if (roles.Contains(UserRoles.CompanyRepresentative)) return UserRoles.CompanyRepresentative;
        return UserRoles.Consumer;
    }

    private async Task<string> GenerateUniqueReferenceNumberAsync(DateTime utcNow, CancellationToken ct)
    {
        var count = await _db.Complaints.IgnoreQueryFilters().CountAsync(ct) + 101;
        var candidate = $"CMP-{utcNow:yyyy}-{count:D6}";
        while (await _db.Complaints.IgnoreQueryFilters().AnyAsync(c => c.ReferenceNumber == candidate, ct))
        {
            count++;
            candidate = $"CMP-{utcNow:yyyy}-{count:D6}";
        }
        return candidate;
    }
}
