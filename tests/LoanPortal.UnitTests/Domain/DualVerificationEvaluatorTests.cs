using LoanPortal.Domain.Enums;
using LoanPortal.Domain.Services;

namespace LoanPortal.UnitTests.Domain;

public class DualVerificationEvaluatorTests
{
    [Theory]
    [InlineData(OfficerDecision.Pending, OfficerDecision.Pending, ApplicationStatus.UnderReview)]
    [InlineData(OfficerDecision.Approve, OfficerDecision.Pending, ApplicationStatus.UnderReview)]
    [InlineData(OfficerDecision.Pending, OfficerDecision.Approve, ApplicationStatus.UnderReview)]
    [InlineData(OfficerDecision.Approve, OfficerDecision.Approve, ApplicationStatus.Approved)]
    [InlineData(OfficerDecision.Reject, OfficerDecision.Pending, ApplicationStatus.Rejected)]
    [InlineData(OfficerDecision.Pending, OfficerDecision.Reject, ApplicationStatus.Rejected)]
    [InlineData(OfficerDecision.Reject, OfficerDecision.Approve, ApplicationStatus.Rejected)]
    [InlineData(OfficerDecision.Approve, OfficerDecision.Reject, ApplicationStatus.Rejected)]
    [InlineData(OfficerDecision.Reject, OfficerDecision.Reject, ApplicationStatus.Rejected)]
    [InlineData(OfficerDecision.Reject, OfficerDecision.RequiresRevision, ApplicationStatus.Rejected)]
    [InlineData(OfficerDecision.RequiresRevision, OfficerDecision.Reject, ApplicationStatus.Rejected)]
    [InlineData(OfficerDecision.RequiresRevision, OfficerDecision.Pending, ApplicationStatus.RequiresRevision)]
    [InlineData(OfficerDecision.Pending, OfficerDecision.RequiresRevision, ApplicationStatus.RequiresRevision)]
    [InlineData(OfficerDecision.RequiresRevision, OfficerDecision.Approve, ApplicationStatus.RequiresRevision)]
    [InlineData(OfficerDecision.Approve, OfficerDecision.RequiresRevision, ApplicationStatus.RequiresRevision)]
    [InlineData(OfficerDecision.RequiresRevision, OfficerDecision.RequiresRevision, ApplicationStatus.RequiresRevision)]
    public void All_sixteen_decision_combinations_follow_the_four_eyes_rule(OfficerDecision slot1, OfficerDecision slot2, ApplicationStatus expected)
    {
        Assert.Equal(expected, DualVerificationEvaluator.Evaluate(slot1, slot2));
    }
}
