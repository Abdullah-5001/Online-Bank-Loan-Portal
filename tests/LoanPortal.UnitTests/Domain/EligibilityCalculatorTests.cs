using LoanPortal.Domain.Services;

namespace LoanPortal.UnitTests.Domain;

public class EligibilityCalculatorTests
{
    private static readonly LendingPolicy Policy = new();

    private static EligibilityResult Assess(decimal salary, decimal business, decimal obligations, decimal amount, int months = 48, decimal rate = 14.5m) =>
        EligibilityCalculator.Assess(new EligibilityInput(salary, business, obligations, amount, months, rate, 300_000m, 7_500_000m), Policy);

    [Fact]
    public void Salaried_applicant_within_40_percent_dbr_is_eligible()
    {
        var r = Assess(300_000m, 0m, 0m, 2_000_000m);

        Assert.True(r.IsEligible);
        Assert.Equal(120_000m, r.MaxAllowedInstallment);
        Assert.True(r.DebtBurdenRatioPercent <= 40m);
        Assert.True(r.MaxEligibleAmount >= 2_000_000m);
    }

    [Fact]
    public void Business_profit_is_recognised_at_80_percent()
    {
        var r = Assess(0m, 500_000m, 0m, 1_000_000m);

        Assert.Equal(400_000m, r.QualifyingMonthlyIncome);
        Assert.Equal(160_000m, r.MaxAllowedInstallment);
    }

    [Fact]
    public void Existing_obligations_reduce_capacity()
    {
        var r = Assess(300_000m, 0m, 100_000m, 2_000_000m);

        Assert.Equal(20_000m, r.MaxAllowedInstallment);
        Assert.Equal(EligibilityOutcome.ExceedsRepaymentCapacity, r.Outcome);
        Assert.Contains("You may borrow up to", r.Message);
    }

    [Fact]
    public void Obligations_above_the_limit_are_ineligible()
    {
        Assert.Equal(EligibilityOutcome.ExistingDebtTooHigh, Assess(200_000m, 0m, 90_000m, 500_000m).Outcome);
    }

    [Fact]
    public void Income_below_minimum_is_ineligible()
    {
        Assert.Equal(EligibilityOutcome.IncomeBelowMinimum, Assess(40_000m, 0m, 0m, 400_000m).Outcome);
    }

    [Theory]
    [InlineData(100_000, EligibilityOutcome.BelowProductMinimum)]
    [InlineData(9_000_000, EligibilityOutcome.AboveProductMaximum)]
    public void Product_limits_are_enforced(double amount, EligibilityOutcome expected)
    {
        Assert.Equal(expected, Assess(2_000_000m, 0m, 0m, (decimal)amount).Outcome);
    }
}
