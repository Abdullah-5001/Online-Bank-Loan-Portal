using LoanPortal.Domain.Common;

namespace LoanPortal.Domain.Entities;

/// <summary>Append-only repayment ledger entry (FR-5.3).</summary>
public class PaymentLog : Entity
{
    private PaymentLog() { }

    internal PaymentLog(Guid loanApplicationId, decimal amountPaid, DateOnly paymentDate, string transactionReference,
        Guid receiptDocumentId, Guid recordedByUserId, DateTime nowUtc)
    {
        LoanApplicationId = loanApplicationId;
        AmountPaid = amountPaid;
        PaymentDate = paymentDate;
        TransactionReference = transactionReference;
        ReceiptDocumentId = receiptDocumentId;
        RecordedByUserId = recordedByUserId;
        RecordedAt = nowUtc;
    }

    public Guid LoanApplicationId { get; private set; }
    public LoanApplication? LoanApplication { get; private set; }
    public decimal AmountPaid { get; private set; }
    public DateOnly PaymentDate { get; private set; }
    public string TransactionReference { get; private set; } = string.Empty;
    public Guid ReceiptDocumentId { get; private set; }
    public EncryptedDocument? ReceiptDocument { get; private set; }
    public Guid RecordedByUserId { get; private set; }
    public DateTime RecordedAt { get; private set; }
}
