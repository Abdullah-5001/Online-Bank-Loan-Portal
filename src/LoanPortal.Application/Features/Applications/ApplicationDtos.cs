using LoanPortal.Domain.Enums;

namespace LoanPortal.Application.Features.Applications;

public sealed record SubmitApplicationRequest(
    Guid LoanProductId,
    decimal RequestedAmount,
    int TenureMonths,
    string? Purpose,
    decimal MonthlySalary,
    decimal MonthlyBusinessProfit,
    decimal ExistingMonthlyObligations,
    IReadOnlyList<Guid> DocumentIds);

public sealed record AssignOfficersRequest(Guid Officer1Id, Guid Officer2Id);

public sealed record OfficerDecisionRequest(OfficerDecision Decision, string? Comments);

public sealed record ResubmitApplicationRequest(IReadOnlyList<Guid> DocumentIds, string? Note);

public sealed record LoanApplicationSummaryDto(
    Guid Id,
    string ReferenceNumber,
    Guid CustomerId,
    string CustomerName,
    string ProductName,
    string Category,
    string CategoryLabel,
    decimal RequestedAmount,
    int TenureMonths,
    decimal AnnualInterestRate,
    decimal MonthlyInstallment,
    decimal TotalPayable,
    decimal TotalPaid,
    decimal OutstandingBalance,
    decimal DebtBurdenRatio,
    string Status,
    string StatusLabel,
    DateTime SubmittedAt,
    DateTime? UpdatedAt,
    string? MyDecision,
    IReadOnlyList<string> Reviewers);

public sealed record CustomerSnapshotDto(Guid Id, string FullName, string Email, string PhoneNumber, string NationalIdNumber,
    string? City, string? HomeAddress, string? ResidencyStatus, string? EmployerName, string? BusinessName, string? BusinessType);

public sealed record ReviewDto(int Slot, string? OfficerName, string Decision, string DecisionLabel, string? Comments, DateTime? DecidedAt, bool IsCurrentUser);

public sealed record DocumentDto(Guid Id, string OriginalFileName, string ContentType, long SizeBytes, string DocumentType, string DocumentTypeLabel, DateTime UploadedAt);

public sealed record PaymentDto(Guid Id, decimal AmountPaid, DateOnly PaymentDate, string TransactionReference, Guid ReceiptDocumentId, DateTime RecordedAt);

public sealed record TimelineEventDto(string Type, string Description, string ActorName, DateTime OccurredAt);

public sealed record ApplicationPermissionsDto(bool CanAssign, bool CanDecide, bool CanResubmit, bool CanRecordPayment);

public sealed record LoanApplicationDetailDto(
    LoanApplicationSummaryDto Summary,
    CustomerSnapshotDto? Customer,
    string? Purpose,
    decimal MonthlySalary,
    decimal MonthlyBusinessProfit,
    decimal ExistingMonthlyObligations,
    decimal QualifyingMonthlyIncome,
    decimal MaxEligibleAmount,
    string KiborTenor,
    decimal KiborRate,
    DateOnly KiborEffectiveDate,
    decimal Spread,
    decimal ProcessingFee,
    decimal TotalInterest,
    DateTime? DecidedAt,
    IReadOnlyList<ReviewDto> Reviews,
    IReadOnlyList<DocumentDto> Documents,
    IReadOnlyList<PaymentDto> Payments,
    IReadOnlyList<TimelineEventDto> Timeline,
    ApplicationPermissionsDto Permissions);
