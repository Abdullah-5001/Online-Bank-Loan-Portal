using LoanPortal.Application.Common;
using LoanPortal.Domain.Entities;
using LoanPortal.Domain.Enums;

namespace LoanPortal.Application.Abstractions;

public interface IUnitOfWork
{
    /// <summary>Persists all tracked changes in one transaction. Translates unique/concurrency violations to <see cref="ConflictException"/>.</summary>
    Task SaveChangesAsync(CancellationToken ct = default);
}

public interface IUserRepository
{
    Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken ct = default);
    Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken ct = default);
    Task<bool> NationalIdExistsAsync(string nationalIdNumber, CancellationToken ct = default);
    Task<PagedResult<User>> ListAsync(UserRole? role, string? search, PageRequest page, CancellationToken ct = default);
    Task<IReadOnlyList<User>> ListActiveOfficersAsync(CancellationToken ct = default);
    Task<int> CountActiveAdministratorsAsync(CancellationToken ct = default);
    void Add(User user);
}

public interface IRefreshTokenRepository
{
    Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default);
    Task<IReadOnlyList<RefreshToken>> ListActiveForUserAsync(Guid userId, DateTime nowUtc, CancellationToken ct = default);
    void Add(RefreshToken token);
}

public interface IKiborRateRepository
{
    /// <summary>Most recent published rate for each tenor.</summary>
    Task<IReadOnlyList<KiborRate>> GetLatestSheetAsync(CancellationToken ct = default);
    /// <summary>The sheet published immediately before the given date (for day-on-day change).</summary>
    Task<IReadOnlyList<KiborRate>> GetSheetBeforeAsync(DateOnly date, CancellationToken ct = default);
    Task<KiborRate?> GetLatestForTenorAsync(KiborTenor tenor, CancellationToken ct = default);
    Task<IReadOnlyList<KiborRate>> GetHistoryAsync(DateOnly fromDate, KiborTenor? tenor, CancellationToken ct = default);
    Task<bool> SheetExistsAsync(DateOnly effectiveDate, CancellationToken ct = default);
    void AddRange(IEnumerable<KiborRate> rates);
}

public interface ILoanProductRepository
{
    Task<LoanProduct?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<LoanProduct>> ListAsync(bool includeInactive, CancellationToken ct = default);
    Task<bool> HasApplicationsAsync(Guid productId, CancellationToken ct = default);
    void Add(LoanProduct product);
    void Remove(LoanProduct product);
}

public sealed record ApplicationFilter(ApplicationStatus? Status, string? Search, PageRequest Page);

public interface ILoanApplicationRepository
{
    /// <summary>Loads the full aggregate (customer, product, assignments + officers, documents, payments, events).</summary>
    Task<LoanApplication?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<LoanApplication>> ListForCustomerAsync(Guid customerId, CancellationToken ct = default);
    Task<IReadOnlyList<LoanApplication>> ListForOfficerAsync(Guid officerId, CancellationToken ct = default);
    Task<PagedResult<LoanApplication>> ListAsync(ApplicationFilter filter, CancellationToken ct = default);
    Task<string> NextReferenceNumberAsync(int year, CancellationToken ct = default);
    Task<IReadOnlyDictionary<Guid, int>> GetActiveReviewCountsAsync(CancellationToken ct = default);
    Task<IReadOnlyDictionary<ApplicationStatus, int>> GetStatusCountsAsync(CancellationToken ct = default);
    Task<PortfolioTotals> GetPortfolioTotalsAsync(DateTime monthStartUtc, CancellationToken ct = default);
    Task<IReadOnlyList<ApplicationEvent>> GetRecentEventsAsync(int take, CancellationToken ct = default);
    void Add(LoanApplication application);
}

public sealed record PortfolioTotals(decimal ApprovedPrincipal, decimal TotalPayable, decimal TotalCollected, decimal CollectedThisMonth, int ActiveLoans);

public interface IDocumentRepository
{
    Task<EncryptedDocument?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<EncryptedDocument>> GetUnattachedAsync(IEnumerable<Guid> ids, Guid ownerId, CancellationToken ct = default);
    void Add(EncryptedDocument document);
}

public sealed record PaymentFilter(Guid? CustomerId, Guid? OfficerId, Guid? ApplicationId, DateOnly? From, DateOnly? To, string? Search);

public interface IPaymentRepository
{
    Task<IReadOnlyList<PaymentLog>> ListAsync(PaymentFilter filter, CancellationToken ct = default);
}
