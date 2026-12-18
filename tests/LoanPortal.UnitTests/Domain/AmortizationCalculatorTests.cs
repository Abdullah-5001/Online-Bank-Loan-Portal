using LoanPortal.Domain.Common;
using LoanPortal.Domain.Services;

namespace LoanPortal.UnitTests.Domain;

public class AmortizationCalculatorTests
{
    [Fact]
    public void Emi_matches_the_week6_worked_example()
    {
        var schedule = AmortizationCalculator.Build(1_500_000m, 14.5m, 36);

        Assert.Equal(51_631.47m, schedule.MonthlyInstallment);
        Assert.Equal(358_732.75m, schedule.TotalInterest);
        Assert.Equal(1_858_732.75m, schedule.TotalPayable);
        Assert.Equal(51_631.30m, schedule.Rows[^1].Installment); // final row absorbs rounding
    }

    [Theory]
    [InlineData(150_000, 16.92, 12)]
    [InlineData(3_200_000, 14.71, 60)]
    [InlineData(15_000_000, 13.96, 240)]
    [InlineData(999_999.99, 17.04, 37)]
    [InlineData(50_000, 0, 7)]
    public void Every_schedule_closes_at_exactly_zero_and_principal_is_fully_repaid(double principal, double rate, int months)
    {
        var p = (decimal)principal;
        var schedule = AmortizationCalculator.Build(p, (decimal)rate, months);

        Assert.Equal(months, schedule.Rows.Count);
        Assert.Equal(0m, schedule.Rows[^1].ClosingBalance);
        Assert.Equal(p, schedule.Rows.Sum(r => r.Principal));
        Assert.Equal(schedule.TotalPayable, schedule.Rows.Sum(r => r.Installment));
    }

    [Fact]
    public void Zero_interest_divides_principal_evenly()
    {
        Assert.Equal(10_000m, AmortizationCalculator.MonthlyInstallment(120_000m, 0m, 12));
    }

    [Fact]
    public void Principal_for_installment_is_the_inverse_of_emi_and_never_exceeds_it()
    {
        var principal = AmortizationCalculator.PrincipalForInstallment(80_000m, 14.71m, 60);
        var emi = AmortizationCalculator.MonthlyInstallment(principal, 14.71m, 60);

        Assert.True(emi <= 80_000m);
        Assert.True(80_000m - emi < 1m);
    }

    [Theory]
    [InlineData(0, 10, 12)]
    [InlineData(1000, -1, 12)]
    [InlineData(1000, 10, 0)]
    [InlineData(1000, 10, 361)]
    public void Invalid_inputs_are_rejected(double principal, double rate, int months)
    {
        Assert.Throws<DomainException>(() => AmortizationCalculator.MonthlyInstallment((decimal)principal, (decimal)rate, months));
    }
}
