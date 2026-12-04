using ConsumerComplaint.Domain.Enums;

namespace ConsumerComplaint.Domain.Common;

/// <summary>
/// Enforces valid complaint status transitions and role permissions across the workflow.
/// </summary>
public static class ComplaintWorkflowRules
{
    private static readonly IReadOnlyDictionary<ComplaintStatus, ComplaintStatus[]> AllowedTransitions =
        new Dictionary<ComplaintStatus, ComplaintStatus[]>
        {
            [ComplaintStatus.Submitted] =
            [
                ComplaintStatus.Acknowledged,
                ComplaintStatus.UnderReview,
                ComplaintStatus.Rejected,
                ComplaintStatus.Escalated
            ],
            [ComplaintStatus.Acknowledged] =
            [
                ComplaintStatus.UnderReview,
                ComplaintStatus.AdditionalInformationRequired,
                ComplaintStatus.InvestigationInProgress,
                ComplaintStatus.Rejected,
                ComplaintStatus.Escalated
            ],
            [ComplaintStatus.UnderReview] =
            [
                ComplaintStatus.AdditionalInformationRequired,
                ComplaintStatus.InvestigationInProgress,
                ComplaintStatus.ResolutionProposed,
                ComplaintStatus.Resolved,
                ComplaintStatus.Rejected,
                ComplaintStatus.Escalated
            ],
            [ComplaintStatus.AdditionalInformationRequired] =
            [
                ComplaintStatus.UnderReview,
                ComplaintStatus.InvestigationInProgress,
                ComplaintStatus.Rejected,
                ComplaintStatus.Escalated
            ],
            [ComplaintStatus.InvestigationInProgress] =
            [
                ComplaintStatus.AdditionalInformationRequired,
                ComplaintStatus.ResolutionProposed,
                ComplaintStatus.Resolved,
                ComplaintStatus.Rejected,
                ComplaintStatus.Escalated
            ],
            [ComplaintStatus.ResolutionProposed] =
            [
                ComplaintStatus.Resolved,
                ComplaintStatus.InvestigationInProgress,
                ComplaintStatus.Closed,
                ComplaintStatus.Escalated,
                ComplaintStatus.Reopened
            ],
            [ComplaintStatus.Resolved] =
            [
                ComplaintStatus.Closed,
                ComplaintStatus.Reopened
            ],
            [ComplaintStatus.Closed] =
            [
                ComplaintStatus.Reopened
            ],
            [ComplaintStatus.Rejected] =
            [
                ComplaintStatus.Reopened,
                ComplaintStatus.Escalated
            ],
            [ComplaintStatus.Escalated] =
            [
                ComplaintStatus.UnderReview,
                ComplaintStatus.InvestigationInProgress,
                ComplaintStatus.AdditionalInformationRequired,
                ComplaintStatus.ResolutionProposed,
                ComplaintStatus.Resolved,
                ComplaintStatus.Rejected,
                ComplaintStatus.Closed
            ],
            [ComplaintStatus.Reopened] =
            [
                ComplaintStatus.UnderReview,
                ComplaintStatus.InvestigationInProgress,
                ComplaintStatus.AdditionalInformationRequired,
                ComplaintStatus.ResolutionProposed,
                ComplaintStatus.Resolved,
                ComplaintStatus.Escalated
            ]
        };

    public static bool IsTransitionAllowed(ComplaintStatus current, ComplaintStatus target)
    {
        if (current == target)
            return false;

        return AllowedTransitions.TryGetValue(current, out var nextStates) && nextStates.Contains(target);
    }

    public static IReadOnlyCollection<ComplaintStatus> GetAllowedNextStatuses(ComplaintStatus current)
    {
        return AllowedTransitions.TryGetValue(current, out var nextStates)
            ? nextStates
            : Array.Empty<ComplaintStatus>();
    }

    public static bool IsRoleAuthorizedForTransition(string role, ComplaintStatus target)
    {
        if (string.Equals(role, UserRoles.Admin, StringComparison.OrdinalIgnoreCase))
            return true;

        if (string.Equals(role, UserRoles.CompanyRepresentative, StringComparison.OrdinalIgnoreCase))
        {
            return target is ComplaintStatus.Acknowledged
                or ComplaintStatus.UnderReview
                or ComplaintStatus.AdditionalInformationRequired
                or ComplaintStatus.InvestigationInProgress
                or ComplaintStatus.ResolutionProposed
                or ComplaintStatus.Resolved
                or ComplaintStatus.Rejected
                or ComplaintStatus.Escalated;
        }

        if (string.Equals(role, UserRoles.Consumer, StringComparison.OrdinalIgnoreCase))
        {
            return target is ComplaintStatus.Closed
                or ComplaintStatus.Reopened
                or ComplaintStatus.Escalated
                or ComplaintStatus.UnderReview; // Responding to AdditionalInformationRequired
        }

        return false;
    }

    public static bool IsTerminalOrResolved(ComplaintStatus status)
        => status is ComplaintStatus.Resolved or ComplaintStatus.Closed or ComplaintStatus.Rejected;
}
