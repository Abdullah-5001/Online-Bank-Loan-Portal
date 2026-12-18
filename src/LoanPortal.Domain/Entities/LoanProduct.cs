using LoanPortal.Domain.Common;
using LoanPortal.Domain.Enums;

namespace LoanPortal.Domain.Entities;

/// <summary>
/// Loan product priced as KIBOR (benchmark tenor) + bank spread (FR-2.1 – FR-2.3).
/// </summary>
public class LoanProduct : Entity
{
    private LoanProduct() { }

    public LoanProduct(string name, string description, LoanCategory category, KiborTenor kiborTenor, decimal spread,
        decimal minAmount, decimal maxAmount, int minTenureMonths, int maxTenureMonths, decimal processingFeePercent)
    {
        Apply(name, description, category, kiborTenor, spread, minAmount, maxAmount, minTenureMonths, maxTenureMonths, processingFeePercent);
        IsActive = true;
    }

    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public LoanCategory Category { get; private set; }
    public KiborTenor KiborTenor { get; private set; }
    /// <summary>Bank margin over KIBOR, in percentage points (e.g. 3.50).</summary>
    public decimal Spread { get; private set; }
    public decimal MinAmount { get; private set; }
    public decimal MaxAmount { get; private set; }
    public int MinTenureMonths { get; private set; }
    public int MaxTenureMonths { get; private set; }
    /// <summary>One-off processing fee as a percentage of the financed amount.</summary>
    public decimal ProcessingFeePercent { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    public void Update(string name, string description, LoanCategory category, KiborTenor kiborTenor, decimal spread,
        decimal minAmount, decimal maxAmount, int minTenureMonths, int maxTenureMonths, decimal processingFeePercent, bool isActive, DateTime nowUtc)
    {
        Apply(name, description, category, kiborTenor, spread, minAmount, maxAmount, minTenureMonths, maxTenureMonths, processingFeePercent);
        IsActive = isActive;
        UpdatedAt = nowUtc;
    }

    public void Deactivate(DateTime nowUtc)
    {
        IsActive = false;
        UpdatedAt = nowUtc;
    }

    /// <summary>Annual rate in percent for a given KIBOR offer rate.</summary>
    public decimal PriceWith(decimal kiborOffer) => Money.RoundRate(kiborOffer + Spread);

    /// <summary>Validates a requested amount and tenure against product limits.</summary>
    public void EnsureRequestIsWithinLimits(decimal amount, int tenureMonths)
    {
        if (!IsActive)
            throw new DomainException($"{Name} is not currently available.");
        if (amount < MinAmount)
            throw new DomainException($"The requested amount is below the {Name} minimum of PKR {MinAmount:N0}.");
        if (amount > MaxAmount)
            throw new DomainException($"The requested amount exceeds the {Name} maximum of PKR {MaxAmount:N0}.");
        if (tenureMonths < MinTenureMonths || tenureMonths > MaxTenureMonths)
            throw new DomainException($"The tenure for {Name} must be between {MinTenureMonths} and {MaxTenureMonths} months.");
    }

    private void Apply(string name, string description, LoanCategory category, KiborTenor kiborTenor, decimal spread,
        decimal minAmount, decimal maxAmount, int minTenureMonths, int maxTenureMonths, decimal processingFeePercent)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("Product name is required.");
        if (spread < 0 || spread > 25) throw new DomainException("Spread must be between 0 and 25 percentage points.");
        if (minAmount <= 0 || maxAmount < minAmount) throw new DomainException("Amount limits must be positive and the maximum must be at least the minimum.");
        if (minTenureMonths < 1 || maxTenureMonths < minTenureMonths || maxTenureMonths > 360)
            throw new DomainException("Tenure limits must be between 1 and 360 months and the maximum must be at least the minimum.");
        if (processingFeePercent < 0 || processingFeePercent > 5) throw new DomainException("Processing fee must be between 0 and 5 percent.");

        Name = name.Trim();
        Description = description.Trim();
        Category = category;
        KiborTenor = kiborTenor;
        Spread = spread;
        MinAmount = minAmount;
        MaxAmount = maxAmount;
        MinTenureMonths = minTenureMonths;
        MaxTenureMonths = maxTenureMonths;
        ProcessingFeePercent = processingFeePercent;
    }
}
