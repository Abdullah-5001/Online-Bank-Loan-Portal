using LoanPortal.Application.Abstractions;
using LoanPortal.Application.Common;
using LoanPortal.Application.Features.Kibor;
using LoanPortal.Domain.Enums;
using LoanPortal.Domain.Services;

namespace LoanPortal.Application.Features.Eligibility;

public sealed record EligibilityRequest(
    Guid LoanProductId,
    decimal RequestedAmount,
    int TenureMonths,
    decimal MonthlySalary,
    decimal MonthlyBusinessProfit,
    decimal ExistingMonthlyObligations);

public sealed record EligibilityResponse(
    bool IsEligible,
    string Outcome,
    string Message,
    string KiborTenor,
    decimal KiborRate,
    DateOnly KiborEffectiveDate,
    decimal Spread,
    decimal AnnualRate,
    decimal QualifyingMonthlyIncome,
    decimal MaxAllowedInstallment,
    decimal MaxEligibleAmount,
    decimal MonthlyInstallment,
    decimal TotalInterest,
    decimal TotalPayable,
    decimal ProcessingFee,
    decimal DebtBurdenRatioPercent,
    decimal DebtBurdenLimitPercent,
    IReadOnlyList<TenureOptionDto> TenureOptions,
    IReadOnlyList<YearBreakdownDto> YearlyBreakdown,
    int? SuggestedTenureMonths,
    decimal? SuggestedAmount);

/// <summary>Installment for the same amount over another standard tenure (comparison table).</summary>
public sealed record TenureOptionDto(int Months, decimal MonthlyInstallment, decimal TotalInterest, decimal TotalPayable, bool IsAffordable, bool IsSelected);

/// <summary>Year-by-year split of the repayment schedule.</summary>
public sealed record YearBreakdownDto(int Year, decimal PrincipalPaid, decimal InterestPaid, decimal ClosingBalance);

public interface IEligibilityService
{
    Task<EligibilityResponse> AssessAsync(EligibilityRequest request, CancellationToken ct = default);
}

/// <summary>Live underwriting quote: KIBOR + spread pricing combined with the DBR affordability test.</summary>
public sealed class EligibilityService(ILoanProductRepository products, IKiborService kibor, LendingPolicy policy) : IEligibilityService
{
    public async Task<EligibilityResponse> AssessAsync(EligibilityRequest r, CancellationToken ct = default)
    {
        Validate(r);
        var product = await products.GetByIdAsync(r.LoanProductId, ct);
        if (product is null || !product.IsActive) throw new NotFoundException("Loan product", r.LoanProductId);
        if (r.TenureMonths < product.MinTenureMonths || r.TenureMonths > product.MaxTenureMonths)
            throw ValidationException.For("tenureMonths", $"Tenure for {product.Name} must be between {product.MinTenureMonths} and {product.MaxTenureMonths} months.");

        var benchmark = await kibor.GetBenchmarkAsync(product.KiborTenor, ct);
        var rate = product.PriceWith(benchmark.Offer);
        var result = EligibilityCalculator.Assess(new EligibilityInput(r.MonthlySalary, r.MonthlyBusinessProfit, r.ExistingMonthlyObligations,
            r.RequestedAmount, r.TenureMonths, rate, product.MinAmount, product.MaxAmount), policy);

        // Industry-standard extras: compare tenures, show the yearly split, and suggest a fix when not eligible.
        var standard = new[] { 6, 12, 24, 36, 48, 60, 84, 120, 180, 240, 300 };
        var tenures = standard.Where(m => m >= product.MinTenureMonths && m <= product.MaxTenureMonths)
            .Append(r.TenureMonths).Distinct().OrderBy(m => m).ToList();
        var withinLimits = r.RequestedAmount >= product.MinAmount && r.RequestedAmount <= product.MaxAmount;
        var options = tenures.Select(m =>
        {
            var s = AmortizationCalculator.Build(r.RequestedAmount, rate, m);
            var affordable = withinLimits && result.MaxAllowedInstallment > 0 && s.MonthlyInstallment <= result.MaxAllowedInstallment
                && result.QualifyingMonthlyIncome >= policy.MinimumMonthlyIncome;
            return new TenureOptionDto(m, s.MonthlyInstallment, s.TotalInterest, s.TotalPayable, affordable, m == r.TenureMonths);
        }).ToList();

        var schedule = AmortizationCalculator.Build(r.RequestedAmount, rate, r.TenureMonths);
        var yearly = schedule.Rows.GroupBy(x => (x.Month - 1) / 12 + 1)
            .Select(g => new YearBreakdownDto(g.Key, g.Sum(x => x.Principal), g.Sum(x => x.Interest), g.Last().ClosingBalance)).ToList();

        int? suggestedTenure = null;
        decimal? suggestedAmount = null;
        if (result.Outcome == EligibilityOutcome.ExceedsRepaymentCapacity)
        {
            suggestedTenure = options.Where(o => o.IsAffordable && o.Months > r.TenureMonths).Select(o => (int?)o.Months).FirstOrDefault();
            if (result.MaxEligibleAmount >= product.MinAmount) suggestedAmount = Math.Floor(result.MaxEligibleAmount / 1000m) * 1000m;
        }

        return new EligibilityResponse(result.IsEligible, result.Outcome.ToString(), result.Message,
            product.KiborTenor.Label(), benchmark.Offer, benchmark.EffectiveDate, product.Spread, rate,
            result.QualifyingMonthlyIncome, result.MaxAllowedInstallment, result.MaxEligibleAmount, result.MonthlyInstallment,
            result.TotalInterest, result.TotalPayable, Domain.Common.Money.Round(r.RequestedAmount * product.ProcessingFeePercent / 100m),
            result.DebtBurdenRatioPercent, policy.MaxDebtBurdenRatio * 100m,
            options, yearly, suggestedTenure, suggestedAmount);
    }

    internal static void Validate(EligibilityRequest r) => new Validator()
        .NotEmpty(r.LoanProductId, "loanProductId", "Loan product")
        .Positive(r.RequestedAmount, "requestedAmount", "Requested amount")
        .Range(r.TenureMonths, 1, 360, "tenureMonths", "Tenure")
        .NonNegative(r.MonthlySalary, "monthlySalary", "Monthly salary")
        .NonNegative(r.MonthlyBusinessProfit, "monthlyBusinessProfit", "Monthly business profit")
        .NonNegative(r.ExistingMonthlyObligations, "existingMonthlyObligations", "Existing obligations")
        .Rule(r.MonthlySalary + r.MonthlyBusinessProfit > 0, "monthlySalary", "Enter your monthly salary and/or business profit.")
        .ThrowIfInvalid();
}
