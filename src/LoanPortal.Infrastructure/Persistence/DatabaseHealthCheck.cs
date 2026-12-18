using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace LoanPortal.Infrastructure.Persistence;

/// <summary>/health reports Unhealthy when PostgreSQL / Neon cannot be reached.</summary>
internal sealed class DatabaseHealthCheck(AppDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default) =>
        await db.Database.CanConnectAsync(ct)
            ? HealthCheckResult.Healthy("Database reachable.")
            : HealthCheckResult.Unhealthy("Database unreachable.");
}
