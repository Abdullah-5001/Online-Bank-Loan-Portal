using LoanPortal.Application.Abstractions;
using LoanPortal.Application.Common;
using LoanPortal.Application.Features.Kibor;
using LoanPortal.Domain.Entities;
using LoanPortal.Domain.Enums;
using LoanPortal.Domain.Services;

namespace LoanPortal.Application.Features.Products;

public sealed record LoanProductDto(
    Guid Id,
    string Name,
    string Description,
    string Category,
    string CategoryLabel,
    string KiborTenor,
    string KiborTenorLabel,
    decimal KiborRate,
    DateOnly? KiborEffectiveDate,
    decimal Spread,
    decimal AnnualRate,
    decimal MinAmount,
    decimal MaxAmount,
    int MinTenureMonths,
    int MaxTenureMonths,
    decimal ProcessingFeePercent,
    bool IsActive);

public sealed record SaveLoanProductRequest(
    string Name,
    string Description,
    LoanCategory Category,
    KiborTenor KiborTenor,
    decimal Spread,
    decimal MinAmount,
    decimal MaxAmount,
    int MinTenureMonths,
    int MaxTenureMonths,
    decimal ProcessingFeePercent,
    bool IsActive = true);

public sealed record ScheduleDto(decimal Principal, decimal AnnualRate, int TenureMonths, decimal MonthlyInstallment,
    decimal TotalInterest, decimal TotalPayable, IReadOnlyList<InstallmentRow> Rows);

public sealed record DeleteProductResult(bool Deleted, bool Deactivated, string Message);

public interface ILoanProductService
{
    Task<IReadOnlyList<LoanProductDto>> ListAsync(bool includeInactive, CancellationToken ct = default);
    Task<LoanProductDto> GetAsync(Guid id, bool allowInactive, CancellationToken ct = default);
    Task<LoanProductDto> CreateAsync(SaveLoanProductRequest request, CancellationToken ct = default);
    Task<LoanProductDto> UpdateAsync(Guid id, SaveLoanProductRequest request, CancellationToken ct = default);
    Task<DeleteProductResult> DeleteAsync(Guid id, CancellationToken ct = default);
    Task<ScheduleDto> QuoteScheduleAsync(Guid id, decimal amount, int tenureMonths, CancellationToken ct = default);
}

/// <summary>UC-04 / UC-05: product catalog priced live as KIBOR + spread.</summary>
public sealed class LoanProductService(
    ILoanProductRepository products,
    IKiborRateRepository kiborRates,
    IKiborService kibor,
    IUnitOfWork uow,
    IClock clock) : ILoanProductService
{
    public async Task<IReadOnlyList<LoanProductDto>> ListAsync(bool includeInactive, CancellationToken ct = default)
    {
        var list = await products.ListAsync(includeInactive, ct);
        var sheet = await kiborRates.GetLatestSheetAsync(ct);
        return list.OrderBy(p => p.Category).ThenBy(p => p.Name).Select(p => Map(p, sheet)).ToList();
    }

    public async Task<LoanProductDto> GetAsync(Guid id, bool allowInactive, CancellationToken ct = default)
    {
        var product = await products.GetByIdAsync(id, ct);
        if (product is null || (!product.IsActive && !allowInactive)) throw new NotFoundException("Loan product", id);
        return Map(product, await kiborRates.GetLatestSheetAsync(ct));
    }

    public async Task<LoanProductDto> CreateAsync(SaveLoanProductRequest r, CancellationToken ct = default)
    {
        Validate(r);
        var product = new LoanProduct(r.Name, r.Description ?? string.Empty, r.Category, r.KiborTenor, r.Spread, r.MinAmount, r.MaxAmount,
            r.MinTenureMonths, r.MaxTenureMonths, r.ProcessingFeePercent);
        product.SetCreatedAt(clock.UtcNow);
        if (!r.IsActive) product.Deactivate(clock.UtcNow);
        products.Add(product);
        await uow.SaveChangesAsync(ct);
        return Map(product, await kiborRates.GetLatestSheetAsync(ct));
    }

    public async Task<LoanProductDto> UpdateAsync(Guid id, SaveLoanProductRequest r, CancellationToken ct = default)
    {
        Validate(r);
        var product = await products.GetByIdAsync(id, ct) ?? throw new NotFoundException("Loan product", id);
        // Existing applications keep their frozen KIBOR + spread snapshot; edits only affect new applications.
        product.Update(r.Name, r.Description ?? string.Empty, r.Category, r.KiborTenor, r.Spread, r.MinAmount, r.MaxAmount,
            r.MinTenureMonths, r.MaxTenureMonths, r.ProcessingFeePercent, r.IsActive, clock.UtcNow);
        await uow.SaveChangesAsync(ct);
        return Map(product, await kiborRates.GetLatestSheetAsync(ct));
    }

    public async Task<DeleteProductResult> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var product = await products.GetByIdAsync(id, ct) ?? throw new NotFoundException("Loan product", id);
        if (await products.HasApplicationsAsync(id, ct))
        {
            product.Deactivate(clock.UtcNow); // UC-04 A2: keep history intact
            await uow.SaveChangesAsync(ct);
            return new DeleteProductResult(false, true, $"{product.Name} has existing applications, so it was deactivated instead of deleted.");
        }
        products.Remove(product);
        await uow.SaveChangesAsync(ct);
        return new DeleteProductResult(true, false, $"{product.Name} was deleted.");
    }

    public async Task<ScheduleDto> QuoteScheduleAsync(Guid id, decimal amount, int tenureMonths, CancellationToken ct = default)
    {
        new Validator().Positive(amount, "amount", "Amount").Range(tenureMonths, 1, 360, "tenureMonths", "Tenure").ThrowIfInvalid();
        var product = await products.GetByIdAsync(id, ct);
        if (product is null || !product.IsActive) throw new NotFoundException("Loan product", id);
        var benchmark = await kibor.GetBenchmarkAsync(product.KiborTenor, ct);
        var schedule = AmortizationCalculator.Build(amount, product.PriceWith(benchmark.Offer), tenureMonths);
        return ToDto(schedule);
    }

    internal static ScheduleDto ToDto(AmortizationSchedule s) =>
        new(s.Principal, s.AnnualRatePercent, s.TenureMonths, s.MonthlyInstallment, s.TotalInterest, s.TotalPayable, s.Rows);

    private static void Validate(SaveLoanProductRequest r) => new Validator()
        .Required(r.Name, "name", "Product name", 100)
        .Optional(r.Description, "description", "Description", 500)
        .Defined(r.Category, "category", "loan category")
        .Defined(r.KiborTenor, "kiborTenor", "KIBOR tenor")
        .Range(r.Spread, 0m, 25m, "spread", "Spread")
        .Positive(r.MinAmount, "minAmount", "Minimum amount")
        .Rule(r.MaxAmount >= r.MinAmount, "maxAmount", "Maximum amount must be at least the minimum amount.")
        .Range(r.MinTenureMonths, 1, 360, "minTenureMonths", "Minimum tenure")
        .Range(r.MaxTenureMonths, 1, 360, "maxTenureMonths", "Maximum tenure")
        .Rule(r.MaxTenureMonths >= r.MinTenureMonths, "maxTenureMonths", "Maximum tenure must be at least the minimum tenure.")
        .Range(r.ProcessingFeePercent, 0m, 5m, "processingFeePercent", "Processing fee")
        .ThrowIfInvalid();

    internal static LoanProductDto Map(LoanProduct p, IReadOnlyList<KiborRate> sheet)
    {
        var rate = sheet.FirstOrDefault(k => k.Tenor == p.KiborTenor);
        var offer = rate?.Offer ?? 0m;
        return new LoanProductDto(p.Id, p.Name, p.Description, p.Category.ToString(), p.Category.Label(), p.KiborTenor.ToString(), p.KiborTenor.Label(),
            offer, rate?.EffectiveDate, p.Spread, rate is null ? 0m : p.PriceWith(offer), p.MinAmount, p.MaxAmount, p.MinTenureMonths, p.MaxTenureMonths,
            p.ProcessingFeePercent, p.IsActive);
    }
}
