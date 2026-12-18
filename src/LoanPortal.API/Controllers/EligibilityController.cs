using LoanPortal.API.Extensions;
using LoanPortal.Application.Features.Eligibility;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LoanPortal.API.Controllers;

/// <summary>Public affordability calculator: KIBOR + spread pricing with the debt-burden-ratio test.</summary>
[Route("api/v1/eligibility")]
public sealed class EligibilityController(IEligibilityService eligibility) : ApiControllerBase
{
    [HttpPost("assess")]
    [AllowAnonymous, EnableRateLimiting(RateLimits.Public)]
    public Task<EligibilityResponse> Assess(EligibilityRequest request, CancellationToken ct) => eligibility.AssessAsync(request, ct);
}
