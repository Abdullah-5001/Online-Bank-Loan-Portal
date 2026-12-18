using LoanPortal.Application.Features.Eligibility;
using LoanPortal.UnitTests.Fakes;

namespace LoanPortal.UnitTests.Application;

public class EligibilityServiceTests
{
    private static EligibilityService Service(TestWorld w) => new(new InMemoryLoanProductRepository(w.Db), w.Kibor, w.Policy);

    [Fact]
    public async Task Quote_includes_tenure_comparison_and_yearly_breakdown()
    {
        var w = new TestWorld();
        var r = await Service(w).AssessAsync(new EligibilityRequest(w.CarLoan.Id, 2_000_000m, 48, 300_000m, 0m, 0m));

        Assert.True(r.IsEligible);
        Assert.Equal(new[] { 12, 24, 36, 48, 60 }, r.TenureOptions.Select(o => o.Months).ToArray());
        Assert.True(r.TenureOptions.Single(o => o.Months == 48).IsSelected);
        Assert.Equal(r.MonthlyInstallment, r.TenureOptions.Single(o => o.IsSelected).MonthlyInstallment);
        Assert.Equal(4, r.YearlyBreakdown.Count);
        Assert.Equal(0m, r.YearlyBreakdown[^1].ClosingBalance);
        Assert.Equal(2_000_000m, r.YearlyBreakdown.Sum(y => y.PrincipalPaid));
        Assert.Null(r.SuggestedTenureMonths);
    }

    [Fact]
    public async Task Unaffordable_quote_suggests_a_longer_tenure_and_a_lower_amount()
    {
        var w = new TestWorld();
        var r = await Service(w).AssessAsync(new EligibilityRequest(w.CarLoan.Id, 3_000_000m, 24, 300_000m, 0m, 0m));

        Assert.False(r.IsEligible);
        Assert.Equal(36, r.SuggestedTenureMonths);
        Assert.NotNull(r.SuggestedAmount);
        Assert.True(r.SuggestedAmount <= r.MaxEligibleAmount);
        Assert.False(r.TenureOptions.Single(o => o.Months == 24).IsAffordable);
    }
}
