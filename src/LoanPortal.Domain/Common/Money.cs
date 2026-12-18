namespace LoanPortal.Domain.Common;

/// <summary>Banking rounding helpers. All money is <see cref="decimal"/>, never double.</summary>
public static class Money
{
    public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    public static decimal RoundRate(decimal value) => Math.Round(value, 4, MidpointRounding.AwayFromZero);
}
