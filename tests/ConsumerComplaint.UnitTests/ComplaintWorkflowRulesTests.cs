using ConsumerComplaint.Domain.Common;
using ConsumerComplaint.Domain.Enums;

namespace ConsumerComplaint.UnitTests;

public class ComplaintWorkflowRulesTests
{
    [Theory]
    [InlineData(ComplaintStatus.Submitted, ComplaintStatus.Acknowledged, true)]
    [InlineData(ComplaintStatus.Submitted, ComplaintStatus.Closed, false)]
    [InlineData(ComplaintStatus.Closed, ComplaintStatus.Reopened, true)]
    [InlineData(ComplaintStatus.Closed, ComplaintStatus.Resolved, false)]
    public void IsTransitionAllowed_EnforcesLifecycle(
        ComplaintStatus current,
        ComplaintStatus target,
        bool expected)
    {
        Assert.Equal(expected, ComplaintWorkflowRules.IsTransitionAllowed(current, target));
    }

    [Theory]
    [InlineData(UserRoles.Consumer, ComplaintStatus.Reopened, true)]
    [InlineData(UserRoles.Consumer, ComplaintStatus.Resolved, false)]
    [InlineData(UserRoles.CompanyRepresentative, ComplaintStatus.Resolved, true)]
    [InlineData(UserRoles.CompanyRepresentative, ComplaintStatus.Closed, false)]
    [InlineData(UserRoles.Admin, ComplaintStatus.Closed, true)]
    public void IsRoleAuthorizedForTransition_EnforcesRolePermissions(
        string role,
        ComplaintStatus target,
        bool expected)
    {
        Assert.Equal(expected, ComplaintWorkflowRules.IsRoleAuthorizedForTransition(role, target));
    }
}
