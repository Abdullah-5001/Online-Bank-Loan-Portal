using LoanPortal.Application.Abstractions;
using LoanPortal.Application.Common;
using LoanPortal.Domain.Entities;
using LoanPortal.Domain.Enums;

namespace LoanPortal.Application.Features.Kibor;

public sealed record KiborRateDto(string Tenor, string TenorLabel, decimal Bid, decimal Offer, decimal Mid, decimal? ChangeBps);

/// <param name="AgeDays">Days since the sheet's effective date (Pakistan business date).</param>
/// <param name="IsStale">True when the latest sheet is more than 7 days old.</param>
public sealed record KiborSheetDto(DateOnly? EffectiveDate, string Source, IReadOnlyList<KiborRateDto> Rates, int? AgeDays = null, bool IsStale = false);

public sealed record KiborHistoryPointDto(DateOnly Date, string Tenor, decimal Bid, decimal Offer);

public sealed record PublishKiborRateItem(KiborTenor Tenor, decimal Bid, decimal Offer);

public sealed record PublishKiborSheetRequest(DateOnly EffectiveDate, string Source, IReadOnlyList<PublishKiborRateItem> Rates);

public interface IKiborService
{
    Task<KiborSheetDto> GetCurrentSheetAsync(CancellationToken ct = default);
    Task<IReadOnlyList<KiborHistoryPointDto>> GetHistoryAsync(int days, KiborTenor? tenor, CancellationToken ct = default);
    Task<KiborSheetDto> PublishSheetAsync(PublishKiborSheetRequest request, Guid adminId, CancellationToken ct = default);
    /// <summary>Latest published rate for a tenor; throws if the bank has never published one.</summary>
    Task<KiborRate> GetBenchmarkAsync(KiborTenor tenor, CancellationToken ct = default);
}

/// <summary>
/// KIBOR benchmark management. Rates are published by an Administrator from the daily SBP sheet
/// and stored with full history, so every loan can be traced to the exact benchmark used.
/// </summary>
public sealed class KiborService(IKiborRateRepository rates, IUnitOfWork uow, IClock clock) : IKiborService
{
    public async Task<KiborSheetDto> GetCurrentSheetAsync(CancellationToken ct = default)
    {
        var latest = await rates.GetLatestSheetAsync(ct);
        if (latest.Count == 0) return new KiborSheetDto(null, "No KIBOR sheet has been published yet.", Array.Empty<KiborRateDto>());

        var effective = latest.Max(r => r.EffectiveDate);
        var previous = await rates.GetSheetBeforeAsync(effective, ct);
        var items = latest.OrderBy(r => r.Tenor).Select(r =>
        {
            var prev = previous.FirstOrDefault(p => p.Tenor == r.Tenor);
            decimal? change = prev is null ? null : (r.Offer - prev.Offer) * 100m;
            return new KiborRateDto(r.Tenor.ToString(), r.Tenor.Label(), r.Bid, r.Offer, r.Mid, change);
        }).ToList();
        var age = clock.Today.DayNumber - effective.DayNumber;
        return new KiborSheetDto(effective, latest.OrderByDescending(r => r.EffectiveDate).First().Source, items, age, age > 7);
    }

    public async Task<IReadOnlyList<KiborHistoryPointDto>> GetHistoryAsync(int days, KiborTenor? tenor, CancellationToken ct = default)
    {
        days = Math.Clamp(days, 7, 730);
        var from = clock.Today.AddDays(-days);
        var history = await rates.GetHistoryAsync(from, tenor, ct);
        return history.OrderBy(h => h.EffectiveDate).ThenBy(h => h.Tenor)
            .Select(h => new KiborHistoryPointDto(h.EffectiveDate, h.Tenor.ToString(), h.Bid, h.Offer)).ToList();
    }

    public async Task<KiborSheetDto> PublishSheetAsync(PublishKiborSheetRequest r, Guid adminId, CancellationToken ct = default)
    {
        var today = clock.Today;
        var v = new Validator()
            .Rule(r.EffectiveDate <= today, "effectiveDate", "The effective date cannot be in the future.")
            .Rule(r.EffectiveDate >= today.AddDays(-30), "effectiveDate", "The effective date cannot be more than 30 days ago.")
            .Required(r.Source, "source", "Source", 150)
            .Rule(r.Rates is { Count: > 0 }, "rates", "Provide rates for every tenor.");
        var allTenors = Enum.GetValues<KiborTenor>();
        if (r.Rates is not null)
        {
            v.Rule(allTenors.All(t => r.Rates.Count(x => x.Tenor == t) == 1), "rates", "Provide exactly one rate for each tenor (1 Week to 1 Year).");
            foreach (var item in r.Rates)
            {
                v.Range(item.Bid, 0.01m, 100m, $"rates.{item.Tenor}.bid", $"{item.Tenor.Label()} bid")
                 .Range(item.Offer, 0.01m, 100m, $"rates.{item.Tenor}.offer", $"{item.Tenor.Label()} offer")
                 .Rule(item.Offer >= item.Bid, $"rates.{item.Tenor}.offer", $"{item.Tenor.Label()} offer must be at least the bid.");
            }
        }
        v.ThrowIfInvalid();

        if (await rates.SheetExistsAsync(r.EffectiveDate, ct))
            throw new ConflictException($"A KIBOR sheet for {r.EffectiveDate:dd MMM yyyy} has already been published.");

        var entities = r.Rates!.Select(x => new KiborRate(x.Tenor, x.Bid, x.Offer, r.EffectiveDate, r.Source, adminId)).ToList();
        foreach (var e in entities) e.SetCreatedAt(clock.UtcNow);
        rates.AddRange(entities);
        await uow.SaveChangesAsync(ct);
        return await GetCurrentSheetAsync(ct);
    }

    public async Task<KiborRate> GetBenchmarkAsync(KiborTenor tenor, CancellationToken ct = default) =>
        await rates.GetLatestForTenorAsync(tenor, ct)
        ?? throw new ConflictException($"No KIBOR rate has been published for the {tenor.Label()} tenor. An administrator must publish the rate sheet first.");
}
