using LoanPortal.Domain.Common;

namespace LoanPortal.Domain.Services;

public sealed record InstallmentRow(int Month, decimal Installment, decimal Interest, decimal Principal, decimal ClosingBalance);

public sealed record AmortizationSchedule(
    decimal Principal,
    decimal AnnualRatePercent,
    int TenureMonths,
    decimal MonthlyInstallment,
    decimal TotalInterest,
    decimal TotalPayable,
    IReadOnlyList<InstallmentRow> Rows);

/// <summary>
/// Equated Monthly Installment (EMI) engine. Uses only 128-bit decimal arithmetic:
/// EMI = P·r·(1+r)^n / ((1+r)^n − 1), r = annual% / 1200.
/// The final installment absorbs the rounding remainder so every schedule closes at exactly 0.00.
/// </summary>
public static class AmortizationCalculator
{
    public const int MaxTenureMonths = 360;

    public static decimal MonthlyInstallment(decimal principal, decimal annualRatePercent, int tenureMonths)
    {
        Guard(principal, annualRatePercent, tenureMonths);
        if (annualRatePercent == 0m) return Money.Round(principal / tenureMonths);

        var r = annualRatePercent / 1200m;
        var factor = Pow(1m + r, tenureMonths);
        return Money.Round(principal * r * factor / (factor - 1m));
    }

    /// <summary>Largest principal whose EMI does not exceed <paramref name="installment"/> (present value of an annuity).</summary>
    public static decimal PrincipalForInstallment(decimal installment, decimal annualRatePercent, int tenureMonths)
    {
        if (installment <= 0) return 0m;
        Guard(1m, annualRatePercent, tenureMonths);
        if (annualRatePercent == 0m) return Money.Round(installment * tenureMonths);

        var r = annualRatePercent / 1200m;
        var factor = Pow(1m + r, tenureMonths);
        // Round down so the resulting EMI never exceeds the allowed installment.
        return Math.Floor(installment * (factor - 1m) / (r * factor) * 100m) / 100m;
    }

    public static AmortizationSchedule Build(decimal principal, decimal annualRatePercent, int tenureMonths)
    {
        var emi = MonthlyInstallment(principal, annualRatePercent, tenureMonths);
        var r = annualRatePercent / 1200m;
        var rows = new List<InstallmentRow>(tenureMonths);
        var balance = principal;
        var totalInterest = 0m;

        for (var month = 1; month <= tenureMonths; month++)
        {
            var interest = Money.Round(balance * r);
            var principalPart = month == tenureMonths ? balance : emi - interest;
            if (principalPart > balance) principalPart = balance;
            balance -= principalPart;
            totalInterest += interest;
            rows.Add(new InstallmentRow(month, principalPart + interest, interest, principalPart, balance));
        }

        return new AmortizationSchedule(principal, annualRatePercent, tenureMonths, emi, totalInterest, principal + totalInterest, rows);
    }

    private static void Guard(decimal principal, decimal annualRatePercent, int tenureMonths)
    {
        if (principal <= 0) throw new DomainException("Principal must be greater than zero.");
        if (annualRatePercent < 0 || annualRatePercent > 100) throw new DomainException("Interest rate must be between 0 and 100 percent.");
        if (tenureMonths < 1 || tenureMonths > MaxTenureMonths) throw new DomainException($"Tenure must be between 1 and {MaxTenureMonths} months.");
    }

    /// <summary>Exact decimal exponentiation by squaring (no double conversion).</summary>
    private static decimal Pow(decimal value, int exponent)
    {
        var result = 1m;
        var b = value;
        var e = exponent;
        while (e > 0)
        {
            if ((e & 1) == 1) result *= b;
            b *= b;
            e >>= 1;
        }
        return result;
    }
}
