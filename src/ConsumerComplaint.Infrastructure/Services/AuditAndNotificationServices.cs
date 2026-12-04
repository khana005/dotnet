using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Application.Interfaces;
using ConsumerComplaint.Domain.Entities;
using ConsumerComplaint.Domain.Enums;
using ConsumerComplaint.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ConsumerComplaint.Infrastructure.Services;

public class AuditService : IAuditService
{
    private readonly ApplicationDbContext _db;

    public AuditService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task LogAsync(
        string? userId,
        string? userEmail,
        string? userRole,
        string action,
        string entityType,
        string entityId,
        string? details = null,
        string? ipAddress = null,
        string? correlationId = null,
        CancellationToken ct = default)
    {
        var entry = new AuditLog
        {
            UserId = userId,
            UserEmail = userEmail,
            UserRole = userRole,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Details = details,
            IpAddress = ipAddress,
            CorrelationId = correlationId,
            TimestampUtc = DateTime.UtcNow
        };
        _db.AuditLogs.Add(entry);
        await _db.SaveChangesAsync(ct);
    }
}

public class NotificationService : INotificationService
{
    private readonly ApplicationDbContext _db;

    public NotificationService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task CreateNotificationAsync(
        string userId,
        string title,
        string message,
        NotificationType type,
        int? complaintId = null,
        string? actionUrl = null,
        NotificationChannel channel = NotificationChannel.InApp,
        CancellationToken ct = default)
    {
        var notification = new Notification
        {
            UserId = userId,
            Title = title,
            Message = message,
            Type = type,
            ComplaintId = complaintId,
            ActionUrl = actionUrl,
            Channel = channel,
            IsRead = false
        };
        _db.Notifications.Add(notification);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<NotificationDto>> GetUserNotificationsAsync(
        string userId,
        bool unreadOnly = false,
        int take = 30,
        CancellationToken ct = default)
    {
        var query = _db.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId);

        if (unreadOnly)
            query = query.Where(n => !n.IsRead);

        return await query
            .OrderByDescending(n => n.CreatedAtUtc)
            .Take(take)
            .Select(n => new NotificationDto
            {
                Id = n.Id,
                ComplaintId = n.ComplaintId,
                Title = n.Title,
                Message = n.Message,
                Type = n.Type,
                IsRead = n.IsRead,
                CreatedAtUtc = n.CreatedAtUtc,
                ActionUrl = n.ActionUrl
            })
            .ToListAsync(ct);
    }

    public async Task<int> GetUnreadCountAsync(string userId, CancellationToken ct = default)
    {
        return await _db.Notifications
            .AsNoTracking()
            .CountAsync(n => n.UserId == userId && !n.IsRead, ct);
    }

    public async Task MarkAsReadAsync(int notificationId, string userId, CancellationToken ct = default)
    {
        var item = await _db.Notifications.FirstOrDefaultAsync(n => n.Id == notificationId && n.UserId == userId, ct);
        if (item is null || item.IsRead) return;

        item.IsRead = true;
        item.ReadAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
    }

    public async Task MarkAllAsReadAsync(string userId, CancellationToken ct = default)
    {
        var unread = await _db.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ToListAsync(ct);

        if (unread.Count == 0) return;

        var now = DateTime.UtcNow;
        foreach (var item in unread)
        {
            item.IsRead = true;
            item.ReadAtUtc = now;
        }
        await _db.SaveChangesAsync(ct);
    }
}

public class SlaMonitorState : ISlaMonitorState
{
    private readonly object _sync = new();
    private DateTime? _lastScanUtc;
    private int _lastEvaluatedCount;
    private int _lastOverdueCount;
    private int _lastEscalationsTriggered;
    private string _engineStatus = "Initializing";

    public DateTime? LastScanUtc { get { lock (_sync) return _lastScanUtc; } }
    public int LastEvaluatedCount { get { lock (_sync) return _lastEvaluatedCount; } }
    public int LastOverdueCount { get { lock (_sync) return _lastOverdueCount; } }
    public int LastEscalationsTriggered { get { lock (_sync) return _lastEscalationsTriggered; } }
    public string EngineStatus { get { lock (_sync) return _engineStatus; } }

    public void UpdateScan(DateTime scanUtc, int evaluated, int overdue, int escalated, string status)
    {
        lock (_sync)
        {
            _lastScanUtc = scanUtc;
            _lastEvaluatedCount = evaluated;
            _lastOverdueCount = overdue;
            _lastEscalationsTriggered = escalated;
            _engineStatus = status;
        }
    }
}
