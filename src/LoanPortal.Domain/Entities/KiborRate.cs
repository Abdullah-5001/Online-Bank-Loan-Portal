using LoanPortal.Domain.Common;
using LoanPortal.Domain.Enums;

namespace LoanPortal.Domain.Entities;

/// <summary>
/// One row of a published KIBOR rate sheet (Karachi Interbank Offered Rate).
/// Lending is priced on the <see cref="Offer"/> side plus the product spread.
/// </summary>
public class KiborRate : Entity
{
    private KiborRate() { }

    public KiborRate(KiborTenor tenor, decimal bid, decimal offer, DateOnly effectiveDate, string source, Guid? publishedByUserId)
    {
        if (bid <= 0 || offer <= 0 || bid > 100 || offer > 100)
            throw new DomainException("KIBOR rates must be between 0 and 100 percent.");
        if (offer < bid)
            throw new DomainException($"The offer rate for {tenor.Label()} cannot be lower than the bid rate.");

        Tenor = tenor;
        Bid = bid;
        Offer = offer;
        EffectiveDate = effectiveDate;
        Source = source.Trim();
        PublishedByUserId = publishedByUserId;
    }

    public KiborTenor Tenor { get; private set; }
    public decimal Bid { get; private set; }
    public decimal Offer { get; private set; }
    public DateOnly EffectiveDate { get; private set; }
    public string Source { get; private set; } = string.Empty;
    public Guid? PublishedByUserId { get; private set; }

    public decimal Mid => Money.RoundRate((Bid + Offer) / 2m);
}
