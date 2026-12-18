using LoanPortal.Application.Abstractions;
using LoanPortal.Application.Common;
using LoanPortal.Application.Features.Kibor;
using LoanPortal.Domain.Enums;

namespace LoanPortal.Application.Features.Dashboard;

public sealed record StatusCountDto(string Status, string Label, int Count);

public sealed record ActivityDto(Guid ApplicationId, string Type, string Description, string ActorName, DateTime OccurredAt);

public sealed record AdminDashboardDto(
    int TotalApplications,
    int AwaitingAssignment,
    int UnderReview,
    int ActiveLoans,
    decimal ApprovedPrincipal,
    decimal OutstandingPortfolio,
    decimal CollectedThisMonth,
    decimal ApprovalRatePercent,
    IReadOnlyList<StatusCountDto> StatusBreakdown,
    IReadOnlyList<ActivityDto> RecentActivity,
    KiborSheetDto Kibor);

public interface IDashboardService
{
    Task<AdminDashboardDto> GetAdminDashboardAsync(CancellationToken ct = default);
}

/// <summary>UC-08: administrator overview including the new-application alert queue.</summary>
public sealed class DashboardService(ILoanApplicationRepository applications, IKiborService kibor, ICurrentUser currentUser, IClock clock) : IDashboardService
{
    public async Task<AdminDashboardDto> GetAdminDashboardAsync(CancellationToken ct = default)
    {
        if (currentUser.Role != UserRole.Administrator) throw new ForbiddenException();

        var counts = await applications.GetStatusCountsAsync(ct);
        int Count(ApplicationStatus s) => counts.TryGetValue(s, out var n) ? n : 0;
        var today = clock.Today;
        var totals = await applications.GetPortfolioTotalsAsync(new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc), ct);
        var events = await applications.GetRecentEventsAsync(8, ct);

        var decided = Count(ApplicationStatus.Approved) + Count(ApplicationStatus.Closed) + Count(ApplicationStatus.Rejected);
        var approvalRate = decided == 0 ? 0m : Math.Round((Count(ApplicationStatus.Approved) + Count(ApplicationStatus.Closed)) * 100m / decided, 1);

        return new AdminDashboardDto(
            counts.Values.Sum(),
            Count(ApplicationStatus.Pending),
            Count(ApplicationStatus.UnderReview),
            totals.ActiveLoans,
            totals.ApprovedPrincipal,
            Math.Max(0m, totals.TotalPayable - totals.TotalCollected),
            totals.CollectedThisMonth,
            approvalRate,
            Enum.GetValues<ApplicationStatus>().Select(s => new StatusCountDto(s.ToString(), s.Label(), Count(s))).ToList(),
            events.Select(e => new ActivityDto(e.LoanApplicationId, e.Type.ToString(), e.Description, e.ActorName, e.OccurredAt)).ToList(),
            await kibor.GetCurrentSheetAsync(ct));
    }
}
