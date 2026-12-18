using LoanPortal.Domain.Common;

namespace LoanPortal.Domain.Services;

/// <summary>Credit policy parameters (bound from configuration).</summary>
public sealed record LendingPolicy
{
    /// <summary>Maximum share of qualifying monthly income that may go to ALL debt installments (SBP consumer-finance PR cap is 50%).</summary>
    public decimal MaxDebtBurdenRatio { get; init; } = 0.40m;
    /// <summary>Share of declared monthly business profit accepted as qualifying income (business income is more volatile than salary).</summary>
    public decimal BusinessProfitRecognition { get; init; } = 0.80m;
    /// <summary>Minimum qualifying monthly income in PKR.</summary>
    public decimal MinimumMonthlyIncome { get; init; } = 50_000m;
}

public sealed record EligibilityInput(
    decimal MonthlySalary,
    decimal MonthlyBusinessProfit,
    decimal ExistingMonthlyObligations,
    decimal RequestedAmount,
    int TenureMonths,
    decimal AnnualRatePercent,
    decimal ProductMinAmount,
    decimal ProductMaxAmount);

public enum EligibilityOutcome
{
    Eligible = 1,
    IncomeBelowMinimum = 2,
    ExistingDebtTooHigh = 3,
    BelowProductMinimum = 4,
    AboveProductMaximum = 5,
    ExceedsRepaymentCapacity = 6
}

public sealed record EligibilityResult(
    EligibilityOutcome Outcome,
    decimal QualifyingMonthlyIncome,
    decimal MaxAllowedInstallment,
    decimal MaxEligibleAmount,
    decimal MonthlyInstallment,
    decimal TotalPayable,
    decimal TotalInterest,
    decimal DebtBurdenRatioPercent,
    string Message)
{
    public bool IsEligible => Outcome == EligibilityOutcome.Eligible;
}

/// <summary>
/// Debt-Burden-Ratio (DBR) underwriting: the new EMI plus existing obligations must stay within
/// <see cref="LendingPolicy.MaxDebtBurdenRatio"/> of qualifying income.
/// </summary>
public static class EligibilityCalculator
{
    public static EligibilityResult Assess(EligibilityInput input, LendingPolicy policy)
    {
        if (input.MonthlySalary < 0 || input.MonthlyBusinessProfit < 0 || input.ExistingMonthlyObligations < 0)
            throw new DomainException("Income and obligations cannot be negative.");

        var income = Money.Round(input.MonthlySalary + input.MonthlyBusinessProfit * policy.BusinessProfitRecognition);
        var maxInstallment = Money.Round(Math.Max(0m, income * policy.MaxDebtBurdenRatio - input.ExistingMonthlyObligations));

        var capacity = maxInstallment > 0
            ? AmortizationCalculator.PrincipalForInstallment(maxInstallment, input.AnnualRatePercent, input.TenureMonths)
            : 0m;
        var maxEligible = Money.Round(Math.Min(capacity, input.ProductMaxAmount));

        var emi = input.RequestedAmount > 0
            ? AmortizationCalculator.MonthlyInstallment(input.RequestedAmount, input.AnnualRatePercent, input.TenureMonths)
            : 0m;
        var schedule = input.RequestedAmount > 0
            ? AmortizationCalculator.Build(input.RequestedAmount, input.AnnualRatePercent, input.TenureMonths)
            : null;
        var dbr = income > 0 ? Money.Round((emi + input.ExistingMonthlyObligations) / income * 100m) : 0m;
        var limitPct = policy.MaxDebtBurdenRatio * 100m;

        (EligibilityOutcome outcome, string message) = true switch
        {
            _ when income < policy.MinimumMonthlyIncome =>
                (EligibilityOutcome.IncomeBelowMinimum, $"Qualifying monthly income of PKR {income:N0} is below the minimum of PKR {policy.MinimumMonthlyIncome:N0}."),
            _ when maxInstallment <= 0 =>
                (EligibilityOutcome.ExistingDebtTooHigh, $"Existing monthly obligations already use the full {limitPct:0}% debt-burden allowance."),
            _ when input.RequestedAmount < input.ProductMinAmount =>
                (EligibilityOutcome.BelowProductMinimum, $"The requested amount is below the product minimum of PKR {input.ProductMinAmount:N0}."),
            _ when input.RequestedAmount > input.ProductMaxAmount =>
                (EligibilityOutcome.AboveProductMaximum, $"The requested amount exceeds the product maximum of PKR {input.ProductMaxAmount:N0}."),
            _ when emi > maxInstallment =>
                (EligibilityOutcome.ExceedsRepaymentCapacity, $"An installment of PKR {emi:N0} exceeds your allowed PKR {maxInstallment:N0}. You may borrow up to PKR {maxEligible:N0} over {input.TenureMonths} months."),
            _ => (EligibilityOutcome.Eligible, $"Eligible. The installment of PKR {emi:N0} keeps your debt-burden ratio at {dbr:0.##}% (limit {limitPct:0}%).")
        };

        return new EligibilityResult(outcome, income, maxInstallment, maxEligible, emi,
            schedule?.TotalPayable ?? 0m, schedule?.TotalInterest ?? 0m, dbr, message);
    }
}
