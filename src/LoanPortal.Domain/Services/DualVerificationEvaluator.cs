using LoanPortal.Domain.Enums;

namespace LoanPortal.Domain.Services;

/// <summary>
/// 4-eyes rule (FR-4.4 / UC-11) as a pure function:
/// any Reject → Rejected; otherwise any Revision → RequiresRevision;
/// both Approve → Approved; otherwise the application stays Under Review.
/// </summary>
public static class DualVerificationEvaluator
{
    public static ApplicationStatus Evaluate(OfficerDecision slot1, OfficerDecision slot2)
    {
        if (slot1 == OfficerDecision.Reject || slot2 == OfficerDecision.Reject) return ApplicationStatus.Rejected;
        if (slot1 == OfficerDecision.RequiresRevision || slot2 == OfficerDecision.RequiresRevision) return ApplicationStatus.RequiresRevision;
        if (slot1 == OfficerDecision.Approve && slot2 == OfficerDecision.Approve) return ApplicationStatus.Approved;
        return ApplicationStatus.UnderReview;
    }
}
