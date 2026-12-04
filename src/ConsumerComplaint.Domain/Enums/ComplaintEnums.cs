namespace ConsumerComplaint.Domain.Enums;

/// <summary>
/// Represents the 11 lifecycle states of a consumer complaint.
/// </summary>
public enum ComplaintStatus
{
    Submitted = 1,
    Acknowledged = 2,
    UnderReview = 3,
    AdditionalInformationRequired = 4,
    InvestigationInProgress = 5,
    ResolutionProposed = 6,
    Resolved = 7,
    Closed = 8,
    Rejected = 9,
    Escalated = 10,
    Reopened = 11
}

/// <summary>
/// Priority tier mapped to configurable SLA policies.
/// </summary>
public enum ComplaintPriority
{
    Critical = 1,
    High = 2,
    Medium = 3,
    Low = 4
}

/// <summary>
/// Automatic or manual escalation tiers.
/// </summary>
public enum EscalationLevel
{
    None = 0,
    Level1_Representative = 1,
    Level2_SeniorManager = 2,
    Level3_PlatformAdmin = 3
}

/// <summary>
/// Classification for uploaded complaint files.
/// </summary>
public enum AttachmentType
{
    Evidence = 1,
    InvestigationReport = 2,
    ResolutionProof = 3
}

/// <summary>
/// Categories for in-app and extensible external notifications.
/// </summary>
public enum NotificationType
{
    ComplaintSubmitted = 1,
    ComplaintAcknowledged = 2,
    InfoRequested = 3,
    ResponseReceived = 4,
    SlaApproaching = 5,
    ComplaintEscalated = 6,
    ComplaintResolved = 7,
    ComplaintReopened = 8,
    SystemAlert = 9
}

/// <summary>
/// Delivery channels supported by the notification architecture.
/// </summary>
public enum NotificationChannel
{
    InApp = 1,
    EmailReady = 2,
    SmsReady = 3
}

/// <summary>
/// Incident severity classification for MedTech / medical-device product complaints.
/// </summary>
public enum IncidentSeverity
{
    None = 0,
    Low = 1,
    Moderate = 2,
    Serious = 3,
    CriticalLifeThreatening = 4
}

/// <summary>
/// Canonical role names used across ASP.NET Core Identity, MVC, and REST APIs.
/// </summary>
public static class UserRoles
{
    public const string Consumer = "Consumer";
    public const string CompanyRepresentative = "CompanyRepresentative";
    public const string Admin = "Admin";

    public static readonly string[] All = [Consumer, CompanyRepresentative, Admin];
}
