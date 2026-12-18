using LoanPortal.API.Extensions;
using LoanPortal.Application.Abstractions;
using LoanPortal.Application.Features.Kibor;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LoanPortal.API.Controllers;

/// <summary>
/// Public readiness check used by the website: lets the UI explain *why* data is missing
/// (database unreachable, no products, no KIBOR sheet) instead of showing empty sections.
/// </summary>
[Route("api/v1/system")]
public sealed class SystemController(ILoanProductRepository products, IKiborService kibor, IHostEnvironment env, ILogger<SystemController> logger) : ApiControllerBase
{
    public sealed record SystemStatusDto(string Status, bool DatabaseReachable, int ActiveProducts, DateOnly? KiborEffectiveDate, bool KiborStale,
        string Environment, IReadOnlyList<string> Issues, DateTime CheckedAtUtc);

    [HttpGet("status")]
    [AllowAnonymous, EnableRateLimiting(RateLimits.Public)]
    public async Task<SystemStatusDto> Status(CancellationToken ct)
    {
        var issues = new List<string>();
        var reachable = true;
        var productCount = 0;
        KiborSheetDto? sheet = null;
        try
        {
            productCount = (await products.ListAsync(false, ct)).Count;
            sheet = await kibor.GetCurrentSheetAsync(ct);
        }
        catch (Exception ex)
        {
            reachable = false;
            logger.LogError(ex, "System status check could not reach the database.");
            issues.Add("The database is not reachable. Check that Neon PostgreSQL is reachable and DATABASE_URL or ConnectionStrings:DefaultConnection is configured, then restart the API.");
        }

        if (reachable && productCount == 0) issues.Add("No active loan products. An administrator can add them under Admin › Loan products (restarting the API re-seeds the standard six).");
        if (reachable && sheet?.EffectiveDate is null) issues.Add("No KIBOR rate sheet has been published, so products cannot be priced.");
        else if (sheet?.IsStale == true) issues.Add($"The latest KIBOR sheet is {sheet.AgeDays} days old. Publish today's SBP sheet under Admin › KIBOR rates.");

        var status = !reachable ? "unavailable" : issues.Count == 0 ? "ok" : "degraded";
        return new SystemStatusDto(status, reachable, productCount, sheet?.EffectiveDate, sheet?.IsStale ?? false, env.EnvironmentName, issues, DateTime.UtcNow);
    }
}
