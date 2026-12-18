using LoanPortal.Application.Abstractions;

namespace LoanPortal.Infrastructure.Time;

public sealed class SystemClock : IClock
{
    /// <summary>Pakistan Standard Time is UTC+5 all year (no daylight saving).</summary>
    public static readonly TimeSpan PakistanOffset = TimeSpan.FromHours(5);

    public DateTime UtcNow => DateTime.UtcNow;
    public DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow + PakistanOffset);
}
