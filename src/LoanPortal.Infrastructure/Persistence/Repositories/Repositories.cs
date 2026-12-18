using LoanPortal.Application.Abstractions;
using LoanPortal.Application.Common;
using LoanPortal.Domain.Entities;
using LoanPortal.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LoanPortal.Infrastructure.Persistence.Repositories;

internal sealed class UserRepository(AppDbContext db) : IUserRepository
{
    public Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default) => db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
    public Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken ct = default) => db.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail, ct);
    public Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken ct = default) => db.Users.AnyAsync(u => u.Email == normalizedEmail, ct);
    public Task<bool> NationalIdExistsAsync(string nationalIdNumber, CancellationToken ct = default) => db.Users.AnyAsync(u => u.NationalIdNumber == nationalIdNumber, ct);
    public Task<int> CountActiveAdministratorsAsync(CancellationToken ct = default) => db.Users.CountAsync(u => u.Role == UserRole.Administrator && u.IsActive, ct);

    public async Task<PagedResult<User>> ListAsync(UserRole? role, string? search, PageRequest page, CancellationToken ct = default)
    {
        var q = db.Users.AsNoTracking();
        if (role.HasValue) q = q.Where(u => u.Role == role.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(u => u.FullName.ToLower().Contains(s) || u.Email.ToLower().Contains(s) || u.NationalIdNumber.ToLower().Contains(s));
        }
        var total = await q.CountAsync(ct);
        var items = await q.OrderBy(u => u.Role).ThenBy(u => u.FullName).Skip(page.Skip).Take(page.SafePageSize).ToListAsync(ct);
        return new PagedResult<User>(items, page.SafePage, page.SafePageSize, total);
    }

    public async Task<IReadOnlyList<User>> ListActiveOfficersAsync(CancellationToken ct = default) =>
        await db.Users.AsNoTracking().Where(u => u.Role == UserRole.LoanOfficer && u.IsActive).OrderBy(u => u.FullName).ToListAsync(ct);

    public void Add(User user) => db.Users.Add(user);
}

internal sealed class RefreshTokenRepository(AppDbContext db) : IRefreshTokenRepository
{
    public Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default) =>
        db.RefreshTokens.Include(t => t.User).FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

    public async Task<IReadOnlyList<RefreshToken>> ListActiveForUserAsync(Guid userId, DateTime nowUtc, CancellationToken ct = default) =>
        await db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null && t.ExpiresAt > nowUtc).ToListAsync(ct);

    public void Add(RefreshToken token) => db.RefreshTokens.Add(token);
}

internal sealed class KiborRateRepository(AppDbContext db) : IKiborRateRepository
{
    public async Task<IReadOnlyList<KiborRate>> GetLatestSheetAsync(CancellationToken ct = default)
    {
        var latestDate = await db.KiborRates.MaxAsync(r => (DateOnly?)r.EffectiveDate, ct);
        if (latestDate is null) return Array.Empty<KiborRate>();
        // Latest rate per tenor (a sheet normally contains every tenor for the same date).
        var candidates = await db.KiborRates.AsNoTracking().Where(r => r.EffectiveDate >= latestDate.Value.AddDays(-31)).ToListAsync(ct);
        return candidates.GroupBy(r => r.Tenor).Select(g => g.OrderByDescending(r => r.EffectiveDate).First()).ToList();
    }

    public async Task<IReadOnlyList<KiborRate>> GetSheetBeforeAsync(DateOnly date, CancellationToken ct = default)
    {
        var previousDate = await db.KiborRates.Where(r => r.EffectiveDate < date).MaxAsync(r => (DateOnly?)r.EffectiveDate, ct);
        if (previousDate is null) return Array.Empty<KiborRate>();
        return await db.KiborRates.AsNoTracking().Where(r => r.EffectiveDate == previousDate.Value).ToListAsync(ct);
    }

    public Task<KiborRate?> GetLatestForTenorAsync(KiborTenor tenor, CancellationToken ct = default) =>
        db.KiborRates.AsNoTracking().Where(r => r.Tenor == tenor).OrderByDescending(r => r.EffectiveDate).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<KiborRate>> GetHistoryAsync(DateOnly fromDate, KiborTenor? tenor, CancellationToken ct = default)
    {
        var q = db.KiborRates.AsNoTracking().Where(r => r.EffectiveDate >= fromDate);
        if (tenor.HasValue) q = q.Where(r => r.Tenor == tenor.Value);
        return await q.OrderBy(r => r.EffectiveDate).ToListAsync(ct);
    }

    public Task<bool> SheetExistsAsync(DateOnly effectiveDate, CancellationToken ct = default) => db.KiborRates.AnyAsync(r => r.EffectiveDate == effectiveDate, ct);
    public void AddRange(IEnumerable<KiborRate> rates) => db.KiborRates.AddRange(rates);
}

internal sealed class LoanProductRepository(AppDbContext db) : ILoanProductRepository
{
    public Task<LoanProduct?> GetByIdAsync(Guid id, CancellationToken ct = default) => db.LoanProducts.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<IReadOnlyList<LoanProduct>> ListAsync(bool includeInactive, CancellationToken ct = default) =>
        await db.LoanProducts.AsNoTracking().Where(p => includeInactive || p.IsActive).ToListAsync(ct);

    public Task<bool> HasApplicationsAsync(Guid productId, CancellationToken ct = default) => db.LoanApplications.AnyAsync(a => a.LoanProductId == productId, ct);
    public void Add(LoanProduct product) => db.LoanProducts.Add(product);
    public void Remove(LoanProduct product) => db.LoanProducts.Remove(product);
}

internal sealed class LoanApplicationRepository(AppDbContext db) : ILoanApplicationRepository
{
    private IQueryable<LoanApplication> Summaries => db.LoanApplications.AsNoTracking()
        .Include(a => a.Customer)
        .Include(a => a.LoanProduct)
        .Include(a => a.Assignments).ThenInclude(x => x.LoanOfficer)
        .Include(a => a.Payments)
        .AsSplitQuery();

    public Task<LoanApplication?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.LoanApplications
            .Include(a => a.Customer)
            .Include(a => a.LoanProduct)
            .Include(a => a.Assignments).ThenInclude(x => x.LoanOfficer)
            .Include(a => a.Documents)
            .Include(a => a.Payments)
            .Include(a => a.Events)
            .AsSplitQuery()
            .FirstOrDefaultAsync(a => a.Id == id, ct);

    public async Task<IReadOnlyList<LoanApplication>> ListForCustomerAsync(Guid customerId, CancellationToken ct = default) =>
        await Summaries.Where(a => a.CustomerId == customerId).OrderByDescending(a => a.SubmittedAt).ToListAsync(ct);

    public async Task<IReadOnlyList<LoanApplication>> ListForOfficerAsync(Guid officerId, CancellationToken ct = default) =>
        await Summaries.Where(a => a.Assignments.Any(x => x.LoanOfficerId == officerId)).OrderByDescending(a => a.UpdatedAt ?? a.SubmittedAt).ToListAsync(ct);

    public async Task<PagedResult<LoanApplication>> ListAsync(ApplicationFilter filter, CancellationToken ct = default)
    {
        var q = Summaries;
        if (filter.Status.HasValue) q = q.Where(a => a.Status == filter.Status.Value);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var s = filter.Search.Trim().ToLower();
            q = q.Where(a => a.ReferenceNumber.ToLower().Contains(s) || a.Customer!.FullName.ToLower().Contains(s) || a.Customer!.NationalIdNumber.ToLower().Contains(s));
        }
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(a => a.SubmittedAt).Skip(filter.Page.Skip).Take(filter.Page.SafePageSize).ToListAsync(ct);
        return new PagedResult<LoanApplication>(items, filter.Page.SafePage, filter.Page.SafePageSize, total);
    }

    public async Task<string> NextReferenceNumberAsync(int year, CancellationToken ct = default)
    {
        // Atomic PostgreSQL sequence: concurrent submissions can never receive the same number (Week 6, challenge 5).
        var next = await db.Database.SqlQueryRaw<int>($"SELECT nextval('\"{AppDbContext.ReferenceSequence}\"')::int AS \"Value\"").SingleAsync(ct);
        return $"LN-{year}-{next:D6}";
    }

    public async Task<IReadOnlyDictionary<Guid, int>> GetActiveReviewCountsAsync(CancellationToken ct = default) =>
        await db.OfficerAssignments.AsNoTracking()
            .Where(x => x.Decision == OfficerDecision.Pending && db.LoanApplications.Any(a => a.Id == x.LoanApplicationId && a.Status == ApplicationStatus.UnderReview))
            .GroupBy(x => x.LoanOfficerId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

    public async Task<IReadOnlyDictionary<ApplicationStatus, int>> GetStatusCountsAsync(CancellationToken ct = default) =>
        await db.LoanApplications.AsNoTracking().GroupBy(a => a.Status).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

    public async Task<PortfolioTotals> GetPortfolioTotalsAsync(DateTime monthStartUtc, CancellationToken ct = default)
    {
        var funded = db.LoanApplications.AsNoTracking().Where(a => a.Status == ApplicationStatus.Approved || a.Status == ApplicationStatus.Closed);
        var approvedPrincipal = await funded.SumAsync(a => (decimal?)a.RequestedAmount, ct) ?? 0m;
        var active = db.LoanApplications.AsNoTracking().Where(a => a.Status == ApplicationStatus.Approved);
        var activePayable = await active.SumAsync(a => (decimal?)a.TotalPayable, ct) ?? 0m;
        var activeCollected = await db.PaymentLogs.AsNoTracking()
            .Where(p => active.Any(a => a.Id == p.LoanApplicationId)).SumAsync(p => (decimal?)p.AmountPaid, ct) ?? 0m;
        var monthStart = DateOnly.FromDateTime(monthStartUtc);
        var collectedThisMonth = await db.PaymentLogs.AsNoTracking().Where(p => p.PaymentDate >= monthStart).SumAsync(p => (decimal?)p.AmountPaid, ct) ?? 0m;
        var activeCount = await active.CountAsync(ct);
        return new PortfolioTotals(approvedPrincipal, activePayable, activeCollected, collectedThisMonth, activeCount);
    }

    public async Task<IReadOnlyList<ApplicationEvent>> GetRecentEventsAsync(int take, CancellationToken ct = default) =>
        await db.ApplicationEvents.AsNoTracking().OrderByDescending(e => e.OccurredAt).Take(take).ToListAsync(ct);

    public void Add(LoanApplication application) => db.LoanApplications.Add(application);
}

internal sealed class DocumentRepository(AppDbContext db) : IDocumentRepository
{
    public Task<EncryptedDocument?> GetByIdAsync(Guid id, CancellationToken ct = default) => db.Documents.FirstOrDefaultAsync(d => d.Id == id, ct);

    public async Task<IReadOnlyList<EncryptedDocument>> GetUnattachedAsync(IEnumerable<Guid> ids, Guid ownerId, CancellationToken ct = default)
    {
        var list = ids.ToList();
        return await db.Documents.Where(d => list.Contains(d.Id) && d.UploadedByUserId == ownerId && d.LoanApplicationId == null).ToListAsync(ct);
    }

    public void Add(EncryptedDocument document) => db.Documents.Add(document);
}

internal sealed class PaymentRepository(AppDbContext db) : IPaymentRepository
{
    public async Task<IReadOnlyList<PaymentLog>> ListAsync(PaymentFilter f, CancellationToken ct = default)
    {
        var q = db.PaymentLogs.AsNoTracking()
            .Include(p => p.LoanApplication).ThenInclude(a => a!.Customer)
            .Include(p => p.LoanApplication).ThenInclude(a => a!.LoanProduct)
            .Include(p => p.ReceiptDocument)
            .AsQueryable();

        if (f.CustomerId.HasValue) q = q.Where(p => p.LoanApplication!.CustomerId == f.CustomerId.Value);
        if (f.OfficerId.HasValue) q = q.Where(p => db.OfficerAssignments.Any(x => x.LoanApplicationId == p.LoanApplicationId && x.LoanOfficerId == f.OfficerId.Value));
        if (f.ApplicationId.HasValue) q = q.Where(p => p.LoanApplicationId == f.ApplicationId.Value);
        if (f.From.HasValue) q = q.Where(p => p.PaymentDate >= f.From.Value);
        if (f.To.HasValue) q = q.Where(p => p.PaymentDate <= f.To.Value);
        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var s = f.Search.Trim().ToLower();
            q = q.Where(p => p.TransactionReference.ToLower().Contains(s) || p.LoanApplication!.ReferenceNumber.ToLower().Contains(s) || p.LoanApplication!.Customer!.FullName.ToLower().Contains(s));
        }
        return await q.OrderByDescending(p => p.PaymentDate).ThenByDescending(p => p.RecordedAt).Take(500).ToListAsync(ct);
    }
}
