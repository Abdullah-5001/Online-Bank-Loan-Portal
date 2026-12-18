using LoanPortal.API.Extensions;
using LoanPortal.Application.Features.Dashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoanPortal.API.Controllers;

[Route("api/v1/dashboard")]
[Authorize(Policy = Policies.Admin)]
public sealed class DashboardController(IDashboardService dashboard) : ApiControllerBase
{
    /// <summary>UC-08: portfolio KPIs, the new-application alert queue and recent activity.</summary>
    [HttpGet("admin")]
    public Task<AdminDashboardDto> Admin(CancellationToken ct) => dashboard.GetAdminDashboardAsync(ct);
}
