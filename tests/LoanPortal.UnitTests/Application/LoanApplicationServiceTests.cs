using LoanPortal.Application.Common;
using LoanPortal.Application.Features.Applications;
using LoanPortal.Application.Features.Payments;
using LoanPortal.Domain.Common;
using LoanPortal.Domain.Enums;
using LoanPortal.UnitTests.Fakes;

namespace LoanPortal.UnitTests.Application;

public class LoanApplicationServiceTests
{
    [Fact]
    public async Task Submission_snapshots_kibor_plus_spread_and_starts_pending()
    {
        var w = new TestWorld();
        var app = await w.SubmitCarLoanAsync();

        Assert.Equal("Pending", app.Summary.Status);
        Assert.Equal(11.00m, app.KiborRate);
        Assert.Equal(3.50m, app.Spread);
        Assert.Equal(14.50m, app.Summary.AnnualInterestRate);
        Assert.StartsWith("LN-2026-", app.Summary.ReferenceNumber);
        Assert.Equal(2, app.Documents.Count);
        Assert.Equal(20_000m, app.ProcessingFee); // 1% of 2,000,000
        Assert.Single(app.Timeline);
    }

    [Fact]
    public async Task Submission_requires_identity_and_income_documents()
    {
        var w = new TestWorld();
        var cnic = await w.UploadAsync(w.Customer, DocumentType.IdentityCard);
        w.CurrentUser.As(w.Customer);

        var ex = await Assert.ThrowsAsync<DomainException>(() => w.Applications.SubmitAsync(
            new SubmitApplicationRequest(w.CarLoan.Id, 1_000_000m, 36, null, 300_000m, 0m, 0m, new[] { cnic })));
        Assert.Contains("statement or salary slip", ex.Message);
    }

    [Fact]
    public async Task Submission_beyond_repayment_capacity_is_refused()
    {
        var w = new TestWorld();
        var ex = await Assert.ThrowsAsync<DomainException>(() => w.SubmitCarLoanAsync(amount: 7_000_000m, tenure: 24, salary: 200_000m));
        Assert.Contains("exceeds your allowed", ex.Message);
    }

    [Fact]
    public async Task A_customer_cannot_use_another_customers_documents()
    {
        var w = new TestWorld();
        var foreign = await w.UploadAsync(w.OtherCustomer, DocumentType.IdentityCard);
        var slip = await w.UploadAsync(w.Customer, DocumentType.SalarySlip);
        w.CurrentUser.As(w.Customer);

        await Assert.ThrowsAsync<ValidationException>(() => w.Applications.SubmitAsync(
            new SubmitApplicationRequest(w.CarLoan.Id, 1_000_000m, 36, null, 300_000m, 0m, 0m, new[] { foreign, slip })));
    }

    [Fact]
    public async Task Admin_must_assign_two_distinct_officers()
    {
        var w = new TestWorld();
        var app = await w.SubmitCarLoanAsync();
        w.CurrentUser.As(w.Admin);

        await Assert.ThrowsAsync<ValidationException>(() => w.Applications.AssignOfficersAsync(app.Summary.Id, new AssignOfficersRequest(w.Officer1.Id, w.Officer1.Id)));
        await Assert.ThrowsAsync<DomainException>(() => w.Applications.AssignOfficersAsync(app.Summary.Id, new AssignOfficersRequest(w.Officer1.Id, w.Customer.Id)));

        var assigned = await w.Applications.AssignOfficersAsync(app.Summary.Id, new AssignOfficersRequest(w.Officer1.Id, w.Officer2.Id));
        Assert.Equal("UnderReview", assigned.Summary.Status);
        Assert.Equal(2, assigned.Reviews.Count);
    }

    [Fact]
    public async Task Both_officers_must_approve_and_peer_decision_stays_hidden_until_then()
    {
        var w = new TestWorld();
        var app = await w.SubmitAndAssignAsync();
        var id = app.Summary.Id;

        w.CurrentUser.As(w.Officer1);
        var afterFirst = await w.Applications.RecordDecisionAsync(id, new OfficerDecisionRequest(OfficerDecision.Approve, "Verified"));
        Assert.Equal("UnderReview", afterFirst.Summary.Status);

        w.CurrentUser.As(w.Officer2);
        var peerView = await w.Applications.GetAsync(id);
        var slot1 = peerView.Reviews.Single(r => r.Slot == 1);
        Assert.Equal("Submitted", slot1.Decision);
        Assert.Null(slot1.Comments);
        Assert.True(peerView.Permissions.CanDecide);

        var final = await w.Applications.RecordDecisionAsync(id, new OfficerDecisionRequest(OfficerDecision.Approve, null));
        Assert.Equal("Approved", final.Summary.Status);
        Assert.NotNull(final.DecidedAt);
    }

    [Fact]
    public async Task Reject_requires_comments_and_an_officer_cannot_decide_twice()
    {
        var w = new TestWorld();
        var app = await w.SubmitAndAssignAsync();
        w.CurrentUser.As(w.Officer1);

        await Assert.ThrowsAsync<ValidationException>(() => w.Applications.RecordDecisionAsync(app.Summary.Id, new OfficerDecisionRequest(OfficerDecision.Reject, "  ")));
        var rejected = await w.Applications.RecordDecisionAsync(app.Summary.Id, new OfficerDecisionRequest(OfficerDecision.Reject, "Fraudulent slip"));
        Assert.Equal("Rejected", rejected.Summary.Status);
        await Assert.ThrowsAsync<DomainException>(() => w.Applications.RecordDecisionAsync(app.Summary.Id, new OfficerDecisionRequest(OfficerDecision.Approve, null)));
    }

    [Fact]
    public async Task An_unassigned_officer_is_forbidden()
    {
        var w = new TestWorld();
        var app = await w.SubmitAndAssignAsync();
        w.CurrentUser.As(w.Officer3);

        await Assert.ThrowsAsync<ForbiddenException>(() => w.Applications.RecordDecisionAsync(app.Summary.Id, new OfficerDecisionRequest(OfficerDecision.Approve, null)));
        await Assert.ThrowsAsync<NotFoundException>(() => w.Applications.GetAsync(app.Summary.Id));
    }

    [Fact]
    public async Task Customers_cannot_see_other_customers_applications_or_officer_names()
    {
        var w = new TestWorld();
        var app = await w.SubmitAndAssignAsync();

        w.CurrentUser.As(w.OtherCustomer);
        await Assert.ThrowsAsync<NotFoundException>(() => w.Applications.GetAsync(app.Summary.Id));

        w.CurrentUser.As(w.Customer);
        var own = await w.Applications.GetAsync(app.Summary.Id);
        Assert.All(own.Reviews, r => Assert.Null(r.OfficerName));
        Assert.Empty(own.Summary.Reviewers);
    }

    [Fact]
    public async Task Revision_then_resubmission_resets_both_reviews()
    {
        var w = new TestWorld();
        var app = await w.SubmitAndAssignAsync();
        w.CurrentUser.As(w.Officer1);
        var revision = await w.Applications.RecordDecisionAsync(app.Summary.Id, new OfficerDecisionRequest(OfficerDecision.RequiresRevision, "Upload a clearer CNIC"));
        Assert.Equal("RequiresRevision", revision.Summary.Status);

        var newDoc = await w.UploadAsync(w.Customer, DocumentType.IdentityCard, "cnic-clear.pdf");
        w.CurrentUser.As(w.Customer);
        var resubmitted = await w.Applications.ResubmitAsync(app.Summary.Id, new ResubmitApplicationRequest(new[] { newDoc }, "Clear scan attached"));

        Assert.Equal("UnderReview", resubmitted.Summary.Status);
        Assert.Equal(3, resubmitted.Documents.Count);
        Assert.All(resubmitted.Reviews, r => Assert.Equal("Pending", r.Decision));
    }

    [Fact]
    public async Task Payments_reduce_the_balance_and_reject_duplicates_and_overpayment()
    {
        var w = new TestWorld();
        var app = await w.ApprovedLoanAsync();
        var emi = app.Summary.MonthlyInstallment;

        var receipt = await w.UploadAsync(w.Customer, DocumentType.RepaymentReceipt, "r1.pdf");
        w.CurrentUser.As(w.Customer);
        var afterPayment = await w.Payments.RecordAsync(app.Summary.Id, new RecordPaymentRequest(emi, DateOnly.FromDateTime(TestWorld.Now), "ibft-001", receipt));
        Assert.Equal(emi, afterPayment.Summary.TotalPaid);
        Assert.Equal(app.Summary.TotalPayable - emi, afterPayment.Summary.OutstandingBalance);

        var receipt2 = await w.UploadAsync(w.Customer, DocumentType.RepaymentReceipt, "r2.pdf");
        w.CurrentUser.As(w.Customer);
        await Assert.ThrowsAsync<DomainException>(() => w.Payments.RecordAsync(app.Summary.Id, new RecordPaymentRequest(emi, DateOnly.FromDateTime(TestWorld.Now), "IBFT-001", receipt2)));
        await Assert.ThrowsAsync<DomainException>(() => w.Payments.RecordAsync(app.Summary.Id, new RecordPaymentRequest(app.Summary.TotalPayable, DateOnly.FromDateTime(TestWorld.Now), "IBFT-002", receipt2)));
    }

    [Fact]
    public async Task Paying_the_full_outstanding_balance_closes_the_loan()
    {
        var w = new TestWorld();
        var app = await w.ApprovedLoanAsync();
        var receipt = await w.UploadAsync(w.Customer, DocumentType.RepaymentReceipt);
        w.CurrentUser.As(w.Customer);

        var closed = await w.Payments.RecordAsync(app.Summary.Id, new RecordPaymentRequest(app.Summary.TotalPayable, DateOnly.FromDateTime(TestWorld.Now), "IBFT-FULL", receipt));
        Assert.Equal("Closed", closed.Summary.Status);
        Assert.Equal(0m, closed.Summary.OutstandingBalance);
    }

    [Fact]
    public async Task Payments_are_only_allowed_on_approved_loans()
    {
        var w = new TestWorld();
        var app = await w.SubmitCarLoanAsync();
        var receipt = await w.UploadAsync(w.Customer, DocumentType.RepaymentReceipt);
        w.CurrentUser.As(w.Customer);

        await Assert.ThrowsAsync<DomainException>(() => w.Payments.RecordAsync(app.Summary.Id, new RecordPaymentRequest(1000m, DateOnly.FromDateTime(TestWorld.Now), "X1", receipt)));
    }

    [Fact]
    public async Task Payment_ledger_is_scoped_by_role()
    {
        var w = new TestWorld();
        var app = await w.ApprovedLoanAsync();
        var receipt = await w.UploadAsync(w.Customer, DocumentType.RepaymentReceipt);
        w.CurrentUser.As(w.Customer);
        await w.Payments.RecordAsync(app.Summary.Id, new RecordPaymentRequest(10_000m, DateOnly.FromDateTime(TestWorld.Now), "IBFT-9", receipt));

        w.CurrentUser.As(w.OtherCustomer);
        Assert.Equal(0, (await w.Payments.GetLedgerAsync(null, null, null, null)).Count);
        w.CurrentUser.As(w.Officer3);
        Assert.Equal(0, (await w.Payments.GetLedgerAsync(null, null, null, null)).Count);
        w.CurrentUser.As(w.Officer1);
        Assert.Equal(1, (await w.Payments.GetLedgerAsync(null, null, null, null)).Count);
        w.CurrentUser.As(w.Admin);
        Assert.Equal(10_000m, (await w.Payments.GetLedgerAsync(null, null, null, null)).TotalAmount);
    }

    [Fact]
    public async Task Payment_dates_follow_the_pakistan_business_day_not_utc()
    {
        var w = new TestWorld();
        var app = await w.ApprovedLoanAsync();
        w.Clock.UtcNow = new DateTime(2026, 11, 16, 20, 0, 0, DateTimeKind.Utc); // 01:00 on 17 Nov in Karachi
        var receipt = await w.UploadAsync(w.Customer, DocumentType.RepaymentReceipt);
        w.CurrentUser.As(w.Customer);

        var result = await w.Payments.RecordAsync(app.Summary.Id, new RecordPaymentRequest(5_000m, new DateOnly(2026, 11, 17), "IBFT-PKT", receipt));
        Assert.Equal(5_000m, result.Summary.TotalPaid);
        var receipt2 = await w.UploadAsync(w.Customer, DocumentType.RepaymentReceipt);
        w.CurrentUser.As(w.Customer);
        await Assert.ThrowsAsync<DomainException>(() => w.Payments.RecordAsync(app.Summary.Id, new RecordPaymentRequest(5_000m, new DateOnly(2026, 11, 18), "IBFT-PKT2", receipt2)));
    }
}
