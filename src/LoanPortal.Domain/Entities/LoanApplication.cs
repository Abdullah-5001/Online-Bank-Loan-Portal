using LoanPortal.Domain.Common;
using LoanPortal.Domain.Enums;
using LoanPortal.Domain.Services;

namespace LoanPortal.Domain.Entities;

/// <summary>
/// Aggregate root for a loan application. Every state transition of the Week 4 state machine
/// is a method here, so business rules cannot be bypassed by controllers or services.
/// </summary>
public class LoanApplication : Entity
{
    private readonly List<OfficerAssignment> _assignments = new();
    private readonly List<EncryptedDocument> _documents = new();
    private readonly List<PaymentLog> _payments = new();
    private readonly List<ApplicationEvent> _events = new();

    private LoanApplication() { }

    public string ReferenceNumber { get; private set; } = string.Empty;
    public Guid CustomerId { get; private set; }
    public User? Customer { get; private set; }
    public Guid LoanProductId { get; private set; }
    public LoanProduct? LoanProduct { get; private set; }
    public string? Purpose { get; private set; }

    public decimal RequestedAmount { get; private set; }
    public int TenureMonths { get; private set; }

    // Underwriting inputs
    public decimal MonthlySalary { get; private set; }
    public decimal MonthlyBusinessProfit { get; private set; }
    public decimal ExistingMonthlyObligations { get; private set; }

    // Pricing snapshot (frozen at submission so later KIBOR / product changes do not alter this loan)
    public KiborTenor KiborTenor { get; private set; }
    public decimal KiborRate { get; private set; }
    public DateOnly KiborEffectiveDate { get; private set; }
    public decimal Spread { get; private set; }
    public decimal AnnualInterestRate { get; private set; }
    public decimal ProcessingFee { get; private set; }

    // Underwriting results
    public decimal MonthlyInstallment { get; private set; }
    public decimal TotalInterest { get; private set; }
    public decimal TotalPayable { get; private set; }
    public decimal QualifyingMonthlyIncome { get; private set; }
    public decimal MaxEligibleAmount { get; private set; }
    public decimal DebtBurdenRatio { get; private set; }

    public ApplicationStatus Status { get; private set; }
    public DateTime SubmittedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }
    public DateTime? DecidedAt { get; private set; }
    public DateTime? ClosedAt { get; private set; }

    /// <summary>PostgreSQL xmin system column — optimistic concurrency between admins/officers.</summary>
    public uint RowVersion { get; private set; }

    public IReadOnlyCollection<OfficerAssignment> Assignments => _assignments;
    public IReadOnlyCollection<EncryptedDocument> Documents => _documents;
    public IReadOnlyCollection<PaymentLog> Payments => _payments;
    public IReadOnlyCollection<ApplicationEvent> Events => _events;

    public decimal TotalPaid => _payments.Sum(p => p.AmountPaid);
    public decimal OutstandingBalance => Math.Max(0m, TotalPayable - TotalPaid);

    /// <summary>UC-06: create a Pending application from a priced, underwritten request.</summary>
    public static LoanApplication Submit(
        string referenceNumber, User customer, LoanProduct product, KiborRate kibor,
        decimal requestedAmount, int tenureMonths, string? purpose,
        decimal monthlySalary, decimal monthlyBusinessProfit, decimal existingObligations,
        EligibilityResult eligibility, IReadOnlyCollection<EncryptedDocument> documents, DateTime nowUtc)
    {
        if (customer.Role != UserRole.Customer) throw new DomainException("Only customers can submit loan applications.");
        if (!customer.IsActive) throw new DomainException("Your account is not active.");
        product.EnsureRequestIsWithinLimits(requestedAmount, tenureMonths);
        if (kibor.Tenor != product.KiborTenor) throw new DomainException("The KIBOR tenor does not match the product benchmark.");
        if (!eligibility.IsEligible) throw new DomainException(eligibility.Message);

        EnsureRequiredDocuments(documents);

        var rate = product.PriceWith(kibor.Offer);
        var schedule = AmortizationCalculator.Build(requestedAmount, rate, tenureMonths);

        var app = new LoanApplication
        {
            ReferenceNumber = referenceNumber,
            CustomerId = customer.Id,
            Customer = customer,
            LoanProductId = product.Id,
            LoanProduct = product,
            Purpose = string.IsNullOrWhiteSpace(purpose) ? null : purpose.Trim(),
            RequestedAmount = requestedAmount,
            TenureMonths = tenureMonths,
            MonthlySalary = monthlySalary,
            MonthlyBusinessProfit = monthlyBusinessProfit,
            ExistingMonthlyObligations = existingObligations,
            KiborTenor = kibor.Tenor,
            KiborRate = kibor.Offer,
            KiborEffectiveDate = kibor.EffectiveDate,
            Spread = product.Spread,
            AnnualInterestRate = rate,
            ProcessingFee = Money.Round(requestedAmount * product.ProcessingFeePercent / 100m),
            MonthlyInstallment = schedule.MonthlyInstallment,
            TotalInterest = schedule.TotalInterest,
            TotalPayable = schedule.TotalPayable,
            QualifyingMonthlyIncome = eligibility.QualifyingMonthlyIncome,
            MaxEligibleAmount = eligibility.MaxEligibleAmount,
            DebtBurdenRatio = eligibility.DebtBurdenRatioPercent,
            Status = ApplicationStatus.Pending,
            SubmittedAt = nowUtc,
            CreatedAt = nowUtc
        };

        foreach (var doc in documents)
        {
            doc.AttachTo(app.Id);
            app._documents.Add(doc);
        }

        app.AddEvent(ApplicationEventType.Submitted,
            $"Application submitted for PKR {requestedAmount:N0} over {tenureMonths} months at {rate:0.00}% (KIBOR {kibor.Offer:0.00}% + {product.Spread:0.00}%).",
            customer.Id, customer.FullName, nowUtc);
        return app;
    }

    /// <summary>UC-09: assign exactly two distinct active Loan Officers.</summary>
    public void AssignOfficers(User officer1, User officer2, User admin, DateTime nowUtc)
    {
        if (Status != ApplicationStatus.Pending)
            throw new DomainException("Only pending applications can be assigned to officers.");
        if (officer1.Id == officer2.Id)
            throw new DomainException("Two different loan officers are required for dual verification.");
        foreach (var officer in new[] { officer1, officer2 })
        {
            if (officer.Role != UserRole.LoanOfficer || !officer.IsActive)
                throw new DomainException($"{officer.FullName} is not an active loan officer.");
        }

        _assignments.Clear();
        _assignments.Add(new OfficerAssignment(Id, officer1.Id, 1, admin.Id, nowUtc));
        _assignments.Add(new OfficerAssignment(Id, officer2.Id, 2, admin.Id, nowUtc));
        ChangeStatus(ApplicationStatus.UnderReview, nowUtc);
        AddEvent(ApplicationEventType.OfficersAssigned,
            $"Assigned to {officer1.FullName} (Slot 1) and {officer2.FullName} (Slot 2) for dual verification.", admin.Id, admin.FullName, nowUtc);
    }

    /// <summary>UC-10 / UC-11: record one officer's independent decision and evaluate the 4-eyes rule.</summary>
    public void RecordDecision(User officer, OfficerDecision decision, string? comments, DateTime nowUtc)
    {
        if (Status != ApplicationStatus.UnderReview)
            throw new DomainException("This application is not accepting officer decisions.");
        if (decision == OfficerDecision.Pending)
            throw new DomainException("Choose Approve, Requires Revision or Reject.");
        var assignment = _assignments.FirstOrDefault(a => a.LoanOfficerId == officer.Id)
            ?? throw new DomainException("You are not assigned to this application.");
        if (assignment.Decision != OfficerDecision.Pending)
            throw new DomainException("Your decision for this review round has already been recorded.");
        if (decision != OfficerDecision.Approve && string.IsNullOrWhiteSpace(comments))
            throw new DomainException("Comments are required when rejecting or requesting a revision.");

        assignment.Decide(decision, comments, nowUtc);
        AddEvent(ApplicationEventType.OfficerDecisionRecorded,
            $"Slot {assignment.Slot} officer recorded: {decision.Label()}.", officer.Id, officer.FullName, nowUtc);

        var slot1 = _assignments.Single(a => a.Slot == 1).Decision;
        var slot2 = _assignments.Single(a => a.Slot == 2).Decision;
        var newStatus = DualVerificationEvaluator.Evaluate(slot1, slot2);
        if (newStatus != Status)
        {
            ChangeStatus(newStatus, nowUtc);
            if (newStatus is ApplicationStatus.Approved or ApplicationStatus.Rejected) DecidedAt = nowUtc;
            AddEvent(ApplicationEventType.StatusChanged, $"Application status changed to {newStatus.Label()}.", null, "System", nowUtc);
        }
    }

    /// <summary>Customer answers a revision request with new documents; both officers review again.</summary>
    public void Resubmit(User customer, IReadOnlyCollection<EncryptedDocument> newDocuments, string? note, DateTime nowUtc)
    {
        if (customer.Id != CustomerId) throw new DomainException("You can only resubmit your own application.");
        if (Status != ApplicationStatus.RequiresRevision) throw new DomainException("Only applications that require revision can be resubmitted.");
        if (newDocuments.Count == 0) throw new DomainException("Upload at least one updated document.");

        foreach (var doc in newDocuments)
        {
            doc.AttachTo(Id);
            _documents.Add(doc);
        }
        foreach (var a in _assignments) a.ResetForNewRound();
        ChangeStatus(ApplicationStatus.UnderReview, nowUtc);
        var suffix = string.IsNullOrWhiteSpace(note) ? string.Empty : $" Note: {note.Trim()}";
        AddEvent(ApplicationEventType.Resubmitted, $"Customer uploaded {newDocuments.Count} updated document(s) and resubmitted.{suffix}", customer.Id, customer.FullName, nowUtc);
    }

    /// <summary>UC-13: record an installment repayment against an approved loan.</summary>
    public PaymentLog RecordPayment(User customer, decimal amount, DateOnly paymentDate, string transactionReference,
        EncryptedDocument receipt, DateTime nowUtc, DateOnly businessToday)
    {
        if (customer.Id != CustomerId) throw new DomainException("You can only record payments for your own loan.");
        if (Status != ApplicationStatus.Approved) throw new DomainException("Repayments can only be recorded for approved, active loans.");
        if (amount <= 0) throw new DomainException("Payment amount must be greater than zero.");
        amount = Money.Round(amount);
        if (amount > OutstandingBalance) throw new DomainException($"The payment exceeds the outstanding balance of PKR {OutstandingBalance:N2}.");
        if (paymentDate > businessToday) throw new DomainException("Payment date cannot be in the future.");
        if (DecidedAt.HasValue && paymentDate < DateOnly.FromDateTime(DecidedAt.Value)) throw new DomainException("Payment date cannot be before the loan was approved.");
        var reference = transactionReference.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(reference)) throw new DomainException("A bank transaction reference is required.");
        if (_payments.Any(p => p.TransactionReference == reference)) throw new DomainException("This transaction reference has already been recorded.");
        if (receipt.DocumentType != Enums.DocumentType.RepaymentReceipt) throw new DomainException("Attach a repayment receipt document.");

        receipt.AttachTo(Id);
        _documents.Add(receipt);
        var payment = new PaymentLog(Id, amount, paymentDate, reference, receipt.Id, customer.Id, nowUtc);
        _payments.Add(payment);
        AddEvent(ApplicationEventType.PaymentRecorded, $"Repayment of PKR {amount:N2} recorded (Ref {reference}).", customer.Id, customer.FullName, nowUtc);

        if (OutstandingBalance == 0m)
        {
            ChangeStatus(ApplicationStatus.Closed, nowUtc);
            ClosedAt = nowUtc;
            AddEvent(ApplicationEventType.LoanClosed, "Loan fully repaid and closed.", null, "System", nowUtc);
        }
        return payment;
    }

    public AmortizationSchedule BuildSchedule() => AmortizationCalculator.Build(RequestedAmount, AnnualInterestRate, TenureMonths);

    private static void EnsureRequiredDocuments(IReadOnlyCollection<EncryptedDocument> documents)
    {
        if (!documents.Any(d => d.DocumentType == DocumentType.IdentityCard))
            throw new DomainException("A CNIC / identity document is required.");
        if (!documents.Any(d => d.DocumentType is DocumentType.FinancialStatement or DocumentType.SalarySlip))
            throw new DomainException("A bank statement or salary slip is required.");
        if (documents.Any(d => d.DocumentType == DocumentType.RepaymentReceipt))
            throw new DomainException("Repayment receipts cannot be attached to a new application.");
    }

    private void ChangeStatus(ApplicationStatus status, DateTime nowUtc)
    {
        Status = status;
        UpdatedAt = nowUtc;
    }

    private void AddEvent(ApplicationEventType type, string description, Guid? actorId, string actorName, DateTime nowUtc) =>
        _events.Add(new ApplicationEvent(Id, type, description, actorId, actorName, nowUtc));
}
