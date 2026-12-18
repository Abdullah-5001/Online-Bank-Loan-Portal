using LoanPortal.Application.Abstractions;
using LoanPortal.Application.Common;
using LoanPortal.Application.Features.Applications;
using LoanPortal.Domain.Enums;

namespace LoanPortal.Application.Features.Payments;

public sealed record RecordPaymentRequest(decimal AmountPaid, DateOnly PaymentDate, string TransactionReference, Guid ReceiptDocumentId);

public sealed record PaymentLedgerEntryDto(
    Guid Id,
    Guid LoanApplicationId,
    string LoanReferenceNumber,
    string CustomerName,
    string ProductName,
    decimal AmountPaid,
    DateOnly PaymentDate,
    string TransactionReference,
    Guid ReceiptDocumentId,
    string ReceiptFileName,
    DateTime RecordedAt);

public sealed record PaymentLedgerDto(IReadOnlyList<PaymentLedgerEntryDto> Entries, decimal TotalAmount, int Count);

public interface IPaymentService
{
    Task<LoanApplicationDetailDto> RecordAsync(Guid applicationId, RecordPaymentRequest request, CancellationToken ct = default);
    Task<PaymentLedgerDto> GetLedgerAsync(Guid? applicationId, DateOnly? from, DateOnly? to, string? search, CancellationToken ct = default);
}

/// <summary>UC-13 / UC-14: repayment receipts and the role-scoped unified payment log (FR-5.2 – FR-5.4).</summary>
public sealed class PaymentService(
    ILoanApplicationRepository applications,
    IPaymentRepository payments,
    IDocumentRepository documents,
    IUserRepository users,
    ICurrentUser currentUser,
    IUnitOfWork uow,
    IClock clock) : IPaymentService
{
    public async Task<LoanApplicationDetailDto> RecordAsync(Guid applicationId, RecordPaymentRequest r, CancellationToken ct = default)
    {
        if (currentUser.Role != UserRole.Customer) throw new ForbiddenException("Only the borrower can record a repayment.");
        new Validator()
            .Positive(r.AmountPaid, "amountPaid", "Amount")
            .Required(r.TransactionReference, "transactionReference", "Transaction reference", 50)
            .NotEmpty(r.ReceiptDocumentId, "receiptDocumentId", "Receipt")
            .ThrowIfInvalid();

        var app = await applications.GetByIdAsync(applicationId, ct);
        if (app is null || app.CustomerId != currentUser.UserId) throw new NotFoundException("Application", applicationId);
        var customer = await users.GetByIdAsync(currentUser.UserId, ct) ?? throw new ForbiddenException();
        var receipt = (await documents.GetUnattachedAsync(new[] { r.ReceiptDocumentId }, customer.Id, ct)).SingleOrDefault()
            ?? throw ValidationException.For("receiptDocumentId", "Upload the receipt first; it must be a new document that belongs to you.");

        app.RecordPayment(customer, r.AmountPaid, r.PaymentDate, r.TransactionReference, receipt, clock.UtcNow, clock.Today);
        await uow.SaveChangesAsync(ct);
        return ApplicationMapper.ToDetail(app, currentUser.UserId, currentUser.Role);
    }

    public async Task<PaymentLedgerDto> GetLedgerAsync(Guid? applicationId, DateOnly? from, DateOnly? to, string? search, CancellationToken ct = default)
    {
        if (from.HasValue && to.HasValue && from > to) throw ValidationException.For("from", "The start date must be before the end date.");

        // FR-5.4: customers see their own logs, officers their assigned customers', administrators everything.
        var filter = currentUser.Role switch
        {
            UserRole.Customer => new PaymentFilter(currentUser.UserId, null, applicationId, from, to, search),
            UserRole.LoanOfficer => new PaymentFilter(null, currentUser.UserId, applicationId, from, to, search),
            UserRole.Administrator => new PaymentFilter(null, null, applicationId, from, to, search),
            _ => throw new ForbiddenException()
        };

        var list = await payments.ListAsync(filter, ct);
        var entries = list.Select(p => new PaymentLedgerEntryDto(p.Id, p.LoanApplicationId,
            p.LoanApplication?.ReferenceNumber ?? string.Empty,
            p.LoanApplication?.Customer?.FullName ?? string.Empty,
            p.LoanApplication?.LoanProduct?.Name ?? string.Empty,
            p.AmountPaid, p.PaymentDate, p.TransactionReference, p.ReceiptDocumentId,
            p.ReceiptDocument?.OriginalFileName ?? "Receipt", p.RecordedAt)).ToList();
        return new PaymentLedgerDto(entries, entries.Sum(e => e.AmountPaid), entries.Count);
    }
}
