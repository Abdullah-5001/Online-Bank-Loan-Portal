using LoanPortal.Domain.Entities;
using LoanPortal.Domain.Enums;

namespace LoanPortal.Application.Features.Applications;

/// <summary>
/// Maps the aggregate to DTOs with role-aware visibility:
/// customers never see officer identities; an officer cannot see the peer's decision until
/// they have recorded their own (independent 4-eyes review).
/// </summary>
internal static class ApplicationMapper
{
    public static LoanApplicationSummaryDto ToSummary(LoanApplication a, Guid viewerId, UserRole viewerRole)
    {
        var mine = a.Assignments.FirstOrDefault(x => x.LoanOfficerId == viewerId);
        IReadOnlyList<string> reviewers = viewerRole == UserRole.Customer
            ? Array.Empty<string>()
            : a.Assignments.OrderBy(x => x.Slot).Select(x => x.LoanOfficer?.FullName ?? "Officer").ToList();

        return new LoanApplicationSummaryDto(a.Id, a.ReferenceNumber, a.CustomerId, a.Customer?.FullName ?? string.Empty,
            a.LoanProduct?.Name ?? string.Empty, a.LoanProduct?.Category.ToString() ?? string.Empty, a.LoanProduct?.Category.Label() ?? string.Empty,
            a.RequestedAmount, a.TenureMonths, a.AnnualInterestRate, a.MonthlyInstallment, a.TotalPayable, a.TotalPaid, a.OutstandingBalance,
            a.DebtBurdenRatio, a.Status.ToString(), a.Status.Label(), a.SubmittedAt, a.UpdatedAt,
            mine?.Decision.ToString(), reviewers);
    }

    public static LoanApplicationDetailDto ToDetail(LoanApplication a, Guid viewerId, UserRole viewerRole)
    {
        var isStaff = viewerRole != UserRole.Customer;
        var mine = a.Assignments.FirstOrDefault(x => x.LoanOfficerId == viewerId);
        var peerHidden = viewerRole == UserRole.LoanOfficer && a.Status == ApplicationStatus.UnderReview && mine?.Decision == OfficerDecision.Pending;
        var customerSeesOutcome = a.Status is ApplicationStatus.RequiresRevision or ApplicationStatus.Rejected or ApplicationStatus.Approved or ApplicationStatus.Closed;

        var reviews = a.Assignments.OrderBy(x => x.Slot).Select(x =>
        {
            var isMe = x.LoanOfficerId == viewerId;
            var hide = (peerHidden && !isMe) || (viewerRole == UserRole.Customer && !customerSeesOutcome);
            return new ReviewDto(
                x.Slot,
                isStaff ? x.LoanOfficer?.FullName : null,
                hide ? (x.Decision == OfficerDecision.Pending ? "Pending" : "Submitted") : x.Decision.ToString(),
                hide ? (x.Decision == OfficerDecision.Pending ? "Pending" : "Decision submitted") : x.Decision.Label(),
                hide ? null : x.Comments,
                hide ? null : x.DecidedAt,
                isMe);
        }).ToList();

        var c = a.Customer;
        var customer = c is null ? null : new CustomerSnapshotDto(c.Id, c.FullName, c.Email, c.PhoneNumber,
            isStaff ? c.NationalIdNumber : MaskCnic(c.NationalIdNumber), c.City, c.HomeAddress, c.ResidencyStatus, c.EmployerName, c.BusinessName, c.BusinessType);

        var permissions = new ApplicationPermissionsDto(
            CanAssign: viewerRole == UserRole.Administrator && a.Status == ApplicationStatus.Pending,
            CanDecide: viewerRole == UserRole.LoanOfficer && a.Status == ApplicationStatus.UnderReview && mine?.Decision == OfficerDecision.Pending,
            CanResubmit: viewerRole == UserRole.Customer && a.CustomerId == viewerId && a.Status == ApplicationStatus.RequiresRevision,
            CanRecordPayment: viewerRole == UserRole.Customer && a.CustomerId == viewerId && a.Status == ApplicationStatus.Approved);

        return new LoanApplicationDetailDto(
            ToSummary(a, viewerId, viewerRole), customer, a.Purpose,
            a.MonthlySalary, a.MonthlyBusinessProfit, a.ExistingMonthlyObligations, a.QualifyingMonthlyIncome, a.MaxEligibleAmount,
            a.KiborTenor.Label(), a.KiborRate, a.KiborEffectiveDate, a.Spread, a.ProcessingFee, a.TotalInterest, a.DecidedAt,
            reviews,
            a.Documents.OrderBy(d => d.UploadedAt).Select(ToDocument).ToList(),
            a.Payments.OrderByDescending(p => p.PaymentDate).ThenByDescending(p => p.RecordedAt)
                .Select(p => new PaymentDto(p.Id, p.AmountPaid, p.PaymentDate, p.TransactionReference, p.ReceiptDocumentId, p.RecordedAt)).ToList(),
            a.Events.OrderBy(e => e.OccurredAt)
                .Select(e => new TimelineEventDto(e.Type.ToString(),
                    viewerRole == UserRole.Customer ? Redact(e)
                    : peerHidden && e.Type == ApplicationEventType.OfficerDecisionRecorded && e.ActorUserId != viewerId ? "Peer officer submitted an independent decision (hidden until you decide)."
                    : e.Description,
                    viewerRole == UserRole.Customer && e.ActorUserId != viewerId && e.ActorName != "System" ? "Harbor Bank" : e.ActorName, e.OccurredAt)).ToList(),
            permissions);
    }

    public static DocumentDto ToDocument(EncryptedDocument d) =>
        new(d.Id, d.OriginalFileName, d.ContentType, d.SizeBytes, d.DocumentType.ToString(), d.DocumentType.Label(), d.UploadedAt);

    private static string Redact(ApplicationEvent e) => e.Type switch
    {
        ApplicationEventType.OfficersAssigned => "Two independent loan officers were assigned to review your application.",
        ApplicationEventType.OfficerDecisionRecorded => "A reviewing officer completed their assessment.",
        _ => e.Description
    };

    private static string MaskCnic(string cnic) => cnic.Length >= 15 ? $"{cnic[..5]}-•••••••-{cnic[^1]}" : cnic;
}
