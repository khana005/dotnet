using ConsumerComplaint.Application.Interfaces;
using ConsumerComplaint.Domain.Common;
using ConsumerComplaint.Domain.Entities;
using ConsumerComplaint.Domain.Enums;
using ConsumerComplaint.Infrastructure.Identity;
using ConsumerComplaint.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ConsumerComplaint.Infrastructure.Services;

public class SlaEvaluationService : ISlaEvaluationService
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly INotificationService _notifications;
    private readonly IAuditService _audit;
    private readonly ISlaMonitorState _monitorState;
    private readonly ILogger<SlaEvaluationService> _logger;

    public SlaEvaluationService(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        INotificationService notifications,
        IAuditService audit,
        ISlaMonitorState monitorState,
        ILogger<SlaEvaluationService> logger)
    {
        _db = db;
        _userManager = userManager;
        _notifications = notifications;
        _audit = audit;
        _monitorState = monitorState;
        _logger = logger;
    }

    public async Task<SlaScanResult> EvaluateSlaAndEscalateAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var warningsSent = 0;
        var escalationsTriggered = 0;
        var failures = 0;

        var policies = await _db.SLAPolicies
            .AsNoTracking()
            .Where(p => p.IsActive)
            .ToDictionaryAsync(p => p.Priority, ct);

        var openComplaints = await _db.Complaints
            .Include(c => c.Consumer)
            .Include(c => c.Company)
            .Include(c => c.AssignedRepresentative)
            .Where(c => c.Status != ComplaintStatus.Resolved
                        && c.Status != ComplaintStatus.Closed
                        && c.Status != ComplaintStatus.Rejected)
            .ToListAsync(ct);

        var admins = await _userManager.GetUsersInRoleAsync(UserRoles.Admin);
        var overdueCount = 0;

        foreach (var complaint in openComplaints)
        {
            try
            {
                policies.TryGetValue(complaint.Priority, out var policy);
                var totalHours = policy?.ResolutionHours ?? complaint.Priority switch
                {
                    ComplaintPriority.Critical => 24,
                    ComplaintPriority.High => 48,
                    ComplaintPriority.Medium => 72,
                    _ => 120
                };
                var warningThresholdPct = policy?.WarningThresholdPercent ?? 75;
                var escalationIntervalHours = policy?.EscalationIntervalHours ?? 24;

                var totalDuration = TimeSpan.FromHours(totalHours);
                var elapsed = now - complaint.CreatedAtUtc;

                // 1. Approaching SLA warning (only sent once, before deadline)
                if (!complaint.SlaWarningSent && now < complaint.SlaDeadlineUtc && totalDuration.TotalSeconds > 0)
                {
                    var pctElapsed = (elapsed.TotalSeconds / totalDuration.TotalSeconds) * 100.0;
                    if (pctElapsed >= warningThresholdPct)
                    {
                        complaint.SlaWarningSent = true;
                        await _db.SaveChangesAsync(ct);

                        if (complaint.AssignedRepresentative is not null)
                        {
                            await _notifications.CreateNotificationAsync(
                                complaint.AssignedRepresentative.UserId,
                                $"SLA Approaching ({complaint.ReferenceNumber})",
                                $"Complaint '{complaint.Title}' is approaching its SLA deadline ({complaint.SlaDeadlineUtc:yyyy-MM-dd HH:mm} UTC).",
                                NotificationType.SlaApproaching,
                                complaint.Id,
                                $"/Company/ComplaintDetails/{complaint.Id}",
                                ct: ct);
                        }
                        warningsSent++;
                    }
                }

                // 2. Overdue automatic escalation (prevent duplicates via EscalationIntervalHours & level check)
                if (now > complaint.SlaDeadlineUtc)
                {
                    overdueCount++;

                    var canEscalateAgain = complaint.LastEscalatedAtUtc is null
                        || (now - complaint.LastEscalatedAtUtc.Value).TotalHours >= escalationIntervalHours;

                    if (canEscalateAgain && complaint.EscalationLevel < EscalationLevel.Level3_PlatformAdmin)
                    {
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
                                ChangedByUserId = "SYSTEM_SLA_ENGINE",
                                ActorName = "Automated SLA Engine",
                                ActorRole = "System",
                                Comments = $"Automatically escalated to {nextLevel} after SLA deadline ({complaint.SlaDeadlineUtc:yyyy-MM-dd HH:mm} UTC) elapsed.",
                                ChangedAtUtc = now
                            });
                        }

                        complaint.EscalationLevel = nextLevel;
                        complaint.LastEscalatedAtUtc = now;

                        var notifiedRoles = nextLevel >= EscalationLevel.Level2_SeniorManager
                            ? $"{UserRoles.CompanyRepresentative},{UserRoles.Admin}"
                            : UserRoles.CompanyRepresentative;

                        complaint.Escalations.Add(new EscalationHistory
                        {
                            FromLevel = prevLevel,
                            ToLevel = nextLevel,
                            Reason = $"Automatic SLA breach escalation (Deadline: {complaint.SlaDeadlineUtc:yyyy-MM-dd HH:mm} UTC).",
                            IsAutomatic = true,
                            TriggeredByUserId = null,
                            NotifiedRoles = notifiedRoles,
                            EscalatedAtUtc = now
                        });

                        await _db.SaveChangesAsync(ct);

                        // Notify Company Representative
                        if (complaint.AssignedRepresentative is not null)
                        {
                            await _notifications.CreateNotificationAsync(
                                complaint.AssignedRepresentative.UserId,
                                $"SLA Escalation [{nextLevel}] ({complaint.ReferenceNumber})",
                                $"Overdue complaint '{complaint.Title}' has been automatically escalated to {nextLevel}.",
                                NotificationType.ComplaintEscalated,
                                complaint.Id,
                                $"/Company/ComplaintDetails/{complaint.Id}",
                                ct: ct);
                        }

                        // Notify Consumer
                        await _notifications.CreateNotificationAsync(
                            complaint.Consumer.UserId,
                            $"Complaint Escalated Automatically ({complaint.ReferenceNumber})",
                            $"Because the SLA deadline passed, your complaint was automatically escalated to {nextLevel}.",
                            NotificationType.ComplaintEscalated,
                            complaint.Id,
                            $"/Complaints/Details/{complaint.Id}",
                            ct: ct);

                        // Notify Administrators for Level 2 & Level 3 (critical escalations)
                        if (nextLevel >= EscalationLevel.Level2_SeniorManager || complaint.Priority == ComplaintPriority.Critical)
                        {
                            foreach (var admin in admins)
                            {
                                await _notifications.CreateNotificationAsync(
                                    admin.Id,
                                    $"Critical SLA Escalation ({complaint.ReferenceNumber})",
                                    $"{complaint.Company.Name}: '{complaint.Title}' escalated to {nextLevel}.",
                                    NotificationType.ComplaintEscalated,
                                    complaint.Id,
                                    $"/Admin/ComplaintDetails/{complaint.Id}",
                                    ct: ct);
                            }
                        }

                        await _audit.LogAsync(
                            null,
                            "sla-engine@system.local",
                            "System",
                            "AutomaticSlaEscalation",
                            nameof(Complaint),
                            complaint.Id.ToString(),
                            $"{complaint.ReferenceNumber} escalated {prevLevel} -> {nextLevel}.",
                            ct: ct);

                        escalationsTriggered++;
                    }
                }
            }
            catch (Exception ex)
            {
                failures++;
                complaint.SlaEvaluationFailureCount++;
                _logger.LogError(ex, "Failed SLA evaluation for complaint {ReferenceNumber} (Attempt #{FailureCount}).",
                    complaint.ReferenceNumber, complaint.SlaEvaluationFailureCount);
            }
        }

        _monitorState.UpdateScan(now, openComplaints.Count, overdueCount, escalationsTriggered, "Healthy");
        return new SlaScanResult(now, openComplaints.Count, warningsSent, escalationsTriggered, failures);
    }
}

/// <summary>
/// Background worker executing periodic SLA deadline monitoring independent of HTTP traffic.
/// </summary>
public class SlaEscalationBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ISlaMonitorState _monitorState;
    private readonly ILogger<SlaEscalationBackgroundService> _logger;
    private readonly TimeSpan _interval;
    private readonly bool _disabled;

    public SlaEscalationBackgroundService(
        IServiceScopeFactory scopeFactory,
        ISlaMonitorState monitorState,
        IConfiguration configuration,
        ILogger<SlaEscalationBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _monitorState = monitorState;
        _logger = logger;

        _disabled = configuration.GetValue<bool>("SlaEngine:DisableHostedWorker");
        var seconds = configuration.GetValue("SlaEngine:ScanIntervalSeconds", 60);
        _interval = TimeSpan.FromSeconds(Math.Clamp(seconds, 15, 3600));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_disabled)
        {
            _logger.LogInformation("SLA Escalation Background Worker is disabled via configuration.");
            return;
        }

        _logger.LogInformation("SLA Escalation Background Worker started with interval {Interval}s.", _interval.TotalSeconds);

        // Short startup delay to allow migrations/seeding to complete cleanly
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

        using var timer = new PeriodicTimer(_interval);
        do
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var evaluator = scope.ServiceProvider.GetRequiredService<ISlaEvaluationService>();
                var result = await evaluator.EvaluateSlaAndEscalateAsync(stoppingToken);

                if (result.WarningsSent > 0 || result.EscalationsTriggered > 0)
                {
                    _logger.LogInformation(
                        "SLA scan complete at {ScanTime}: Evaluated={Evaluated}, Warnings={Warnings}, Escalated={Escalated}, Failures={Failures}.",
                        result.ScannedAtUtc, result.EvaluatedCount, result.WarningsSent, result.EscalationsTriggered, result.FailuresCount);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled error in SLA Escalation Background Worker cycle.");
                _monitorState.UpdateScan(DateTime.UtcNow, 0, 0, 0, "Degraded");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
