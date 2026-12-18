using LoanPortal.Application.Abstractions;
using LoanPortal.Application.Common;
using LoanPortal.Application.Features.Eligibility;
using LoanPortal.Application.Features.Kibor;
using LoanPortal.Application.Features.Products;
using LoanPortal.Domain.Entities;
using LoanPortal.Domain.Enums;
using LoanPortal.Domain.Services;

namespace LoanPortal.Application.Features.Applications;

public interface ILoanApplicationService
{
    Task<LoanApplicationDetailDto> SubmitAsync(SubmitApplicationRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<LoanApplicationSummaryDto>> ListMineAsync(CancellationToken ct = default);
    Task<IReadOnlyList<LoanApplicationSummaryDto>> ListAssignedAsync(CancellationToken ct = default);
    Task<PagedResult<LoanApplicationSummaryDto>> ListAllAsync(ApplicationStatus? status, string? search, PageRequest page, CancellationToken ct = default);
    Task<LoanApplicationDetailDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<ScheduleDto> GetScheduleAsync(Guid id, CancellationToken ct = default);
    Task<LoanApplicationDetailDto> AssignOfficersAsync(Guid id, AssignOfficersRequest request, CancellationToken ct = default);
    Task<LoanApplicationDetailDto> RecordDecisionAsync(Guid id, OfficerDecisionRequest request, CancellationToken ct = default);
    Task<LoanApplicationDetailDto> ResubmitAsync(Guid id, ResubmitApplicationRequest request, CancellationToken ct = default);
}

/// <summary>UC-06 – UC-12: submission, admin triage, dual-officer review and customer tracking.</summary>
public sealed class LoanApplicationService(
    ILoanApplicationRepository applications,
    ILoanProductRepository products,
    IUserRepository users,
    IDocumentRepository documents,
    IKiborService kibor,
    LendingPolicy policy,
    ICurrentUser currentUser,
    IUnitOfWork uow,
    IClock clock) : ILoanApplicationService
{
    public async Task<LoanApplicationDetailDto> SubmitAsync(SubmitApplicationRequest r, CancellationToken ct = default)
    {
        RequireRole(UserRole.Customer);
        EligibilityService.Validate(new EligibilityRequest(r.LoanProductId, r.RequestedAmount, r.TenureMonths, r.MonthlySalary, r.MonthlyBusinessProfit, r.ExistingMonthlyObligations));
        new Validator()
            .Optional(r.Purpose, "purpose", "Purpose", 300)
            .Rule(r.DocumentIds is { Count: > 0 and <= 10 }, "documentIds", "Attach between 1 and 10 documents.")
            .ThrowIfInvalid();

        var customer = await users.GetByIdAsync(currentUser.UserId, ct) ?? throw new ForbiddenException();
        var product = await products.GetByIdAsync(r.LoanProductId, ct);
        if (product is null || !product.IsActive) throw new NotFoundException("Loan product", r.LoanProductId);

        var ids = r.DocumentIds.Distinct().ToList();
        var docs = await documents.GetUnattachedAsync(ids, customer.Id, ct);
        if (docs.Count != ids.Count)
            throw ValidationException.For("documentIds", "One or more documents are invalid, already used, or do not belong to you.");

        var benchmark = await kibor.GetBenchmarkAsync(product.KiborTenor, ct);
        var rate = product.PriceWith(benchmark.Offer);
        var eligibility = EligibilityCalculator.Assess(new EligibilityInput(r.MonthlySalary, r.MonthlyBusinessProfit, r.ExistingMonthlyObligations,
            r.RequestedAmount, r.TenureMonths, rate, product.MinAmount, product.MaxAmount), policy);

        var now = clock.UtcNow;
        var reference = await applications.NextReferenceNumberAsync(now.Year, ct);
        var app = LoanApplication.Submit(reference, customer, product, benchmark, r.RequestedAmount, r.TenureMonths, r.Purpose,
            r.MonthlySalary, r.MonthlyBusinessProfit, r.ExistingMonthlyObligations, eligibility, docs, now);

        applications.Add(app);
        await uow.SaveChangesAsync(ct);
        return ApplicationMapper.ToDetail(app, currentUser.UserId, currentUser.Role);
    }

    public async Task<IReadOnlyList<LoanApplicationSummaryDto>> ListMineAsync(CancellationToken ct = default)
    {
        RequireRole(UserRole.Customer);
        var list = await applications.ListForCustomerAsync(currentUser.UserId, ct);
        return list.Select(a => ApplicationMapper.ToSummary(a, currentUser.UserId, currentUser.Role)).ToList();
    }

    public async Task<IReadOnlyList<LoanApplicationSummaryDto>> ListAssignedAsync(CancellationToken ct = default)
    {
        RequireRole(UserRole.LoanOfficer);
        var list = await applications.ListForOfficerAsync(currentUser.UserId, ct);
        return list.Select(a => ApplicationMapper.ToSummary(a, currentUser.UserId, currentUser.Role)).ToList();
    }

    public async Task<PagedResult<LoanApplicationSummaryDto>> ListAllAsync(ApplicationStatus? status, string? search, PageRequest page, CancellationToken ct = default)
    {
        RequireRole(UserRole.Administrator);
        var result = await applications.ListAsync(new ApplicationFilter(status, search, page), ct);
        return new PagedResult<LoanApplicationSummaryDto>(
            result.Items.Select(a => ApplicationMapper.ToSummary(a, currentUser.UserId, currentUser.Role)).ToList(),
            result.Page, result.PageSize, result.TotalCount);
    }

    public async Task<LoanApplicationDetailDto> GetAsync(Guid id, CancellationToken ct = default)
    {
        var app = await LoadAuthorizedAsync(id, ct);
        return ApplicationMapper.ToDetail(app, currentUser.UserId, currentUser.Role);
    }

    public async Task<ScheduleDto> GetScheduleAsync(Guid id, CancellationToken ct = default)
    {
        var app = await LoadAuthorizedAsync(id, ct);
        return LoanProductService.ToDto(app.BuildSchedule());
    }

    public async Task<LoanApplicationDetailDto> AssignOfficersAsync(Guid id, AssignOfficersRequest r, CancellationToken ct = default)
    {
        RequireRole(UserRole.Administrator);
        new Validator()
            .NotEmpty(r.Officer1Id, "officer1Id", "Officer for Slot 1")
            .NotEmpty(r.Officer2Id, "officer2Id", "Officer for Slot 2")
            .Rule(r.Officer1Id != r.Officer2Id, "officer2Id", "Choose two different officers for dual verification.")
            .ThrowIfInvalid();

        var app = await applications.GetByIdAsync(id, ct) ?? throw new NotFoundException("Application", id);
        var admin = await users.GetByIdAsync(currentUser.UserId, ct) ?? throw new ForbiddenException();
        var officer1 = await users.GetByIdAsync(r.Officer1Id, ct) ?? throw new NotFoundException("Officer", r.Officer1Id);
        var officer2 = await users.GetByIdAsync(r.Officer2Id, ct) ?? throw new NotFoundException("Officer", r.Officer2Id);

        app.AssignOfficers(officer1, officer2, admin, clock.UtcNow);
        await uow.SaveChangesAsync(ct);
        return ApplicationMapper.ToDetail(app, currentUser.UserId, currentUser.Role);
    }

    public async Task<LoanApplicationDetailDto> RecordDecisionAsync(Guid id, OfficerDecisionRequest r, CancellationToken ct = default)
    {
        RequireRole(UserRole.LoanOfficer);
        new Validator()
            .Defined(r.Decision, "decision", "decision")
            .Rule(r.Decision != OfficerDecision.Pending, "decision", "Choose Approve, Requires Revision or Reject.")
            .Rule(r.Decision == OfficerDecision.Approve || !string.IsNullOrWhiteSpace(r.Comments), "comments", "Comments are required when rejecting or requesting a revision.")
            .Optional(r.Comments, "comments", "Comments", 1000)
            .ThrowIfInvalid();

        var app = await applications.GetByIdAsync(id, ct) ?? throw new NotFoundException("Application", id);
        if (app.Assignments.All(a => a.LoanOfficerId != currentUser.UserId)) throw new ForbiddenException("You are not assigned to this application.");
        var officer = await users.GetByIdAsync(currentUser.UserId, ct) ?? throw new ForbiddenException();

        app.RecordDecision(officer, r.Decision, r.Comments, clock.UtcNow);
        await uow.SaveChangesAsync(ct);
        return ApplicationMapper.ToDetail(app, currentUser.UserId, currentUser.Role);
    }

    public async Task<LoanApplicationDetailDto> ResubmitAsync(Guid id, ResubmitApplicationRequest r, CancellationToken ct = default)
    {
        RequireRole(UserRole.Customer);
        new Validator()
            .Rule(r.DocumentIds is { Count: > 0 and <= 10 }, "documentIds", "Attach between 1 and 10 updated documents.")
            .Optional(r.Note, "note", "Note", 500)
            .ThrowIfInvalid();

        var app = await LoadAuthorizedAsync(id, ct);
        var customer = await users.GetByIdAsync(currentUser.UserId, ct) ?? throw new ForbiddenException();
        var ids = r.DocumentIds.Distinct().ToList();
        var docs = await documents.GetUnattachedAsync(ids, customer.Id, ct);
        if (docs.Count != ids.Count) throw ValidationException.For("documentIds", "One or more documents are invalid, already used, or do not belong to you.");
        if (docs.Any(d => d.DocumentType == DocumentType.RepaymentReceipt)) throw ValidationException.For("documentIds", "Repayment receipts cannot be used for a revision.");

        app.Resubmit(customer, docs, r.Note, clock.UtcNow);
        await uow.SaveChangesAsync(ct);
        return ApplicationMapper.ToDetail(app, currentUser.UserId, currentUser.Role);
    }

    /// <summary>Owner, assigned officer or administrator. Others get 404 so existence is not revealed.</summary>
    private async Task<LoanApplication> LoadAuthorizedAsync(Guid id, CancellationToken ct)
    {
        var app = await applications.GetByIdAsync(id, ct) ?? throw new NotFoundException("Application", id);
        var allowed = currentUser.Role switch
        {
            UserRole.Administrator => true,
            UserRole.Customer => app.CustomerId == currentUser.UserId,
            UserRole.LoanOfficer => app.Assignments.Any(a => a.LoanOfficerId == currentUser.UserId),
            _ => false
        };
        if (!allowed) throw new NotFoundException("Application", id);
        return app;
    }

    private void RequireRole(UserRole role)
    {
        if (!currentUser.IsAuthenticated || currentUser.Role != role) throw new ForbiddenException();
    }
}
