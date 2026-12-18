using System.Reflection;
using LoanPortal.Application.Abstractions;
using LoanPortal.Application.Common;
using LoanPortal.Domain.Entities;
using LoanPortal.Domain.Enums;

namespace LoanPortal.UnitTests.Fakes;

/// <summary>
/// In-memory implementation of every repository port. Lets use cases be tested without SQL Server
/// (and doubles as a lightweight demo store). Navigation properties are fixed up on read, like EF Core does.
/// </summary>
public sealed class InMemoryDatabase
{
    public List<User> Users { get; } = new();
    public List<RefreshToken> RefreshTokens { get; } = new();
    public List<KiborRate> KiborRates { get; } = new();
    public List<LoanProduct> Products { get; } = new();
    public List<LoanApplication> Applications { get; } = new();
    public List<EncryptedDocument> Documents { get; } = new();
    public int SaveCount { get; private set; }
    private int _sequence = 100000;
    public readonly object Sync = new();

    public int NextSequence() => Interlocked.Increment(ref _sequence);
    internal void Saved() => SaveCount++;

    public void FixUp()
    {
        foreach (var t in RefreshTokens.Where(t => t.User is null)) Nav.Set(t, nameof(RefreshToken.User), Users.FirstOrDefault(u => u.Id == t.UserId));
        foreach (var app in Applications)
        {
            if (app.Customer is null) Nav.Set(app, nameof(LoanApplication.Customer), Users.FirstOrDefault(u => u.Id == app.CustomerId));
            if (app.LoanProduct is null) Nav.Set(app, nameof(LoanApplication.LoanProduct), Products.FirstOrDefault(p => p.Id == app.LoanProductId));
            foreach (var a in app.Assignments.Where(a => a.LoanOfficer is null)) Nav.Set(a, nameof(OfficerAssignment.LoanOfficer), Users.FirstOrDefault(u => u.Id == a.LoanOfficerId));
            foreach (var d in app.Documents.Where(d => !Documents.Contains(d))) Documents.Add(d);
            foreach (var p in app.Payments)
            {
                if (p.LoanApplication is null) Nav.Set(p, nameof(PaymentLog.LoanApplication), app);
                if (p.ReceiptDocument is null) Nav.Set(p, nameof(PaymentLog.ReceiptDocument), Documents.FirstOrDefault(d => d.Id == p.ReceiptDocumentId));
            }
        }
    }
}

internal static class Nav
{
    public static void Set(object target, string property, object? value)
    {
        if (value is null) return;
        var prop = target.GetType().GetProperty(property, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        prop?.GetSetMethod(true)?.Invoke(target, new[] { value });
    }
}

public sealed class InMemoryUnitOfWork(InMemoryDatabase db) : IUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken ct = default)
    {
        lock (db.Sync) { db.FixUp(); db.Saved(); }
        return Task.CompletedTask;
    }
}

public sealed class InMemoryUserRepository(InMemoryDatabase db) : IUserRepository
{
    public Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default) => Task.FromResult(db.Users.FirstOrDefault(u => u.Id == id));
    public Task<User?> GetByEmailAsync(string email, CancellationToken ct = default) => Task.FromResult(db.Users.FirstOrDefault(u => u.Email == email));
    public Task<bool> EmailExistsAsync(string email, CancellationToken ct = default) => Task.FromResult(db.Users.Any(u => u.Email == email));
    public Task<bool> NationalIdExistsAsync(string cnic, CancellationToken ct = default) => Task.FromResult(db.Users.Any(u => u.NationalIdNumber == cnic));
    public Task<int> CountActiveAdministratorsAsync(CancellationToken ct = default) => Task.FromResult(db.Users.Count(u => u.Role == UserRole.Administrator && u.IsActive));

    public Task<PagedResult<User>> ListAsync(UserRole? role, string? search, PageRequest page, CancellationToken ct = default)
    {
        var q = db.Users.AsEnumerable();
        if (role.HasValue) q = q.Where(u => u.Role == role);
        if (!string.IsNullOrWhiteSpace(search)) q = q.Where(u => (u.FullName + u.Email + u.NationalIdNumber).Contains(search.Trim(), StringComparison.OrdinalIgnoreCase));
        var all = q.OrderBy(u => u.Role).ThenBy(u => u.FullName).ToList();
        return Task.FromResult(new PagedResult<User>(all.Skip(page.Skip).Take(page.SafePageSize).ToList(), page.SafePage, page.SafePageSize, all.Count));
    }

    public Task<IReadOnlyList<User>> ListActiveOfficersAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<User>>(db.Users.Where(u => u.Role == UserRole.LoanOfficer && u.IsActive).OrderBy(u => u.FullName).ToList());

    public void Add(User user) => db.Users.Add(user);
}

public sealed class InMemoryRefreshTokenRepository(InMemoryDatabase db) : IRefreshTokenRepository
{
    public Task<RefreshToken?> GetByHashAsync(string hash, CancellationToken ct = default)
    {
        db.FixUp();
        return Task.FromResult(db.RefreshTokens.FirstOrDefault(t => t.TokenHash == hash));
    }

    public Task<IReadOnlyList<RefreshToken>> ListActiveForUserAsync(Guid userId, DateTime nowUtc, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<RefreshToken>>(db.RefreshTokens.Where(t => t.UserId == userId && t.IsActive(nowUtc)).ToList());

    public void Add(RefreshToken token) => db.RefreshTokens.Add(token);
}

public sealed class InMemoryKiborRateRepository(InMemoryDatabase db) : IKiborRateRepository
{
    public Task<IReadOnlyList<KiborRate>> GetLatestSheetAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<KiborRate>>(db.KiborRates.GroupBy(r => r.Tenor).Select(g => g.OrderByDescending(r => r.EffectiveDate).First()).ToList());

    public Task<IReadOnlyList<KiborRate>> GetSheetBeforeAsync(DateOnly date, CancellationToken ct = default)
    {
        var prev = db.KiborRates.Where(r => r.EffectiveDate < date).Select(r => (DateOnly?)r.EffectiveDate).DefaultIfEmpty().Max();
        return Task.FromResult<IReadOnlyList<KiborRate>>(prev is null ? new List<KiborRate>() : db.KiborRates.Where(r => r.EffectiveDate == prev).ToList());
    }

    public Task<KiborRate?> GetLatestForTenorAsync(KiborTenor tenor, CancellationToken ct = default) =>
        Task.FromResult(db.KiborRates.Where(r => r.Tenor == tenor).OrderByDescending(r => r.EffectiveDate).FirstOrDefault());

    public Task<IReadOnlyList<KiborRate>> GetHistoryAsync(DateOnly fromDate, KiborTenor? tenor, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<KiborRate>>(db.KiborRates.Where(r => r.EffectiveDate >= fromDate && (tenor == null || r.Tenor == tenor)).OrderBy(r => r.EffectiveDate).ToList());

    public Task<bool> SheetExistsAsync(DateOnly date, CancellationToken ct = default) => Task.FromResult(db.KiborRates.Any(r => r.EffectiveDate == date));
    public void AddRange(IEnumerable<KiborRate> rates) => db.KiborRates.AddRange(rates);
}

public sealed class InMemoryLoanProductRepository(InMemoryDatabase db) : ILoanProductRepository
{
    public Task<LoanProduct?> GetByIdAsync(Guid id, CancellationToken ct = default) => Task.FromResult(db.Products.FirstOrDefault(p => p.Id == id));
    public Task<IReadOnlyList<LoanProduct>> ListAsync(bool includeInactive, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<LoanProduct>>(db.Products.Where(p => includeInactive || p.IsActive).ToList());
    public Task<bool> HasApplicationsAsync(Guid id, CancellationToken ct = default) => Task.FromResult(db.Applications.Any(a => a.LoanProductId == id));
    public void Add(LoanProduct product) => db.Products.Add(product);
    public void Remove(LoanProduct product) => db.Products.Remove(product);
}

public sealed class InMemoryLoanApplicationRepository(InMemoryDatabase db) : ILoanApplicationRepository
{
    private IEnumerable<LoanApplication> All { get { db.FixUp(); return db.Applications; } }

    public Task<LoanApplication?> GetByIdAsync(Guid id, CancellationToken ct = default) => Task.FromResult(All.FirstOrDefault(a => a.Id == id));
    public Task<IReadOnlyList<LoanApplication>> ListForCustomerAsync(Guid customerId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<LoanApplication>>(All.Where(a => a.CustomerId == customerId).OrderByDescending(a => a.SubmittedAt).ToList());
    public Task<IReadOnlyList<LoanApplication>> ListForOfficerAsync(Guid officerId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<LoanApplication>>(All.Where(a => a.Assignments.Any(x => x.LoanOfficerId == officerId)).OrderByDescending(a => a.UpdatedAt ?? a.SubmittedAt).ToList());

    public Task<PagedResult<LoanApplication>> ListAsync(ApplicationFilter f, CancellationToken ct = default)
    {
        var q = All;
        if (f.Status.HasValue) q = q.Where(a => a.Status == f.Status);
        if (!string.IsNullOrWhiteSpace(f.Search)) q = q.Where(a => (a.ReferenceNumber + a.Customer?.FullName + a.Customer?.NationalIdNumber).Contains(f.Search.Trim(), StringComparison.OrdinalIgnoreCase));
        var list = q.OrderByDescending(a => a.SubmittedAt).ToList();
        return Task.FromResult(new PagedResult<LoanApplication>(list.Skip(f.Page.Skip).Take(f.Page.SafePageSize).ToList(), f.Page.SafePage, f.Page.SafePageSize, list.Count));
    }

    public Task<string> NextReferenceNumberAsync(int year, CancellationToken ct = default) => Task.FromResult($"LN-{year}-{db.NextSequence():D6}");

    public Task<IReadOnlyDictionary<Guid, int>> GetActiveReviewCountsAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, int>>(All.Where(a => a.Status == ApplicationStatus.UnderReview)
            .SelectMany(a => a.Assignments).Where(x => x.Decision == OfficerDecision.Pending)
            .GroupBy(x => x.LoanOfficerId).ToDictionary(g => g.Key, g => g.Count()));

    public Task<IReadOnlyDictionary<ApplicationStatus, int>> GetStatusCountsAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyDictionary<ApplicationStatus, int>>(All.GroupBy(a => a.Status).ToDictionary(g => g.Key, g => g.Count()));

    public Task<PortfolioTotals> GetPortfolioTotalsAsync(DateTime monthStartUtc, CancellationToken ct = default)
    {
        var funded = All.Where(a => a.Status is ApplicationStatus.Approved or ApplicationStatus.Closed).ToList();
        var active = funded.Where(a => a.Status == ApplicationStatus.Approved).ToList();
        var month = DateOnly.FromDateTime(monthStartUtc);
        return Task.FromResult(new PortfolioTotals(funded.Sum(a => a.RequestedAmount), active.Sum(a => a.TotalPayable), active.Sum(a => a.TotalPaid),
            All.SelectMany(a => a.Payments).Where(p => p.PaymentDate >= month).Sum(p => p.AmountPaid), active.Count));
    }

    public Task<IReadOnlyList<ApplicationEvent>> GetRecentEventsAsync(int take, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ApplicationEvent>>(All.SelectMany(a => a.Events).OrderByDescending(e => e.OccurredAt).Take(take).ToList());

    public void Add(LoanApplication application) => db.Applications.Add(application);
}

public sealed class InMemoryDocumentRepository(InMemoryDatabase db) : IDocumentRepository
{
    public Task<EncryptedDocument?> GetByIdAsync(Guid id, CancellationToken ct = default) => Task.FromResult(db.Documents.FirstOrDefault(d => d.Id == id));
    public Task<IReadOnlyList<EncryptedDocument>> GetUnattachedAsync(IEnumerable<Guid> ids, Guid ownerId, CancellationToken ct = default)
    {
        var set = ids.ToHashSet();
        return Task.FromResult<IReadOnlyList<EncryptedDocument>>(db.Documents.Where(d => set.Contains(d.Id) && d.UploadedByUserId == ownerId && !d.IsAttached).ToList());
    }
    public void Add(EncryptedDocument document) => db.Documents.Add(document);
}

public sealed class InMemoryPaymentRepository(InMemoryDatabase db) : IPaymentRepository
{
    public Task<IReadOnlyList<PaymentLog>> ListAsync(PaymentFilter f, CancellationToken ct = default)
    {
        db.FixUp();
        var q = db.Applications.SelectMany(a => a.Payments.Select(p => (a, p)));
        if (f.CustomerId.HasValue) q = q.Where(x => x.a.CustomerId == f.CustomerId);
        if (f.OfficerId.HasValue) q = q.Where(x => x.a.Assignments.Any(s => s.LoanOfficerId == f.OfficerId));
        if (f.ApplicationId.HasValue) q = q.Where(x => x.a.Id == f.ApplicationId);
        if (f.From.HasValue) q = q.Where(x => x.p.PaymentDate >= f.From);
        if (f.To.HasValue) q = q.Where(x => x.p.PaymentDate <= f.To);
        if (!string.IsNullOrWhiteSpace(f.Search)) q = q.Where(x => (x.p.TransactionReference + x.a.ReferenceNumber + x.a.Customer?.FullName).Contains(f.Search.Trim(), StringComparison.OrdinalIgnoreCase));
        return Task.FromResult<IReadOnlyList<PaymentLog>>(q.Select(x => x.p).OrderByDescending(p => p.PaymentDate).ThenByDescending(p => p.RecordedAt).ToList());
    }
}
