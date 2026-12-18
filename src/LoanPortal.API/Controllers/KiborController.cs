using LoanPortal.API.Extensions;
using LoanPortal.Application.Abstractions;
using LoanPortal.Application.Features.Kibor;
using LoanPortal.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LoanPortal.API.Controllers;

/// <summary>KIBOR benchmark rates: public read, administrator publish.</summary>
[Route("api/v1/kibor")]
public sealed class KiborController(IKiborService kibor, ICurrentUser currentUser) : ApiControllerBase
{
    [HttpGet("current")]
    [AllowAnonymous, EnableRateLimiting(RateLimits.Public)]
    public Task<KiborSheetDto> Current(CancellationToken ct) => kibor.GetCurrentSheetAsync(ct);

    [HttpGet("history")]
    [AllowAnonymous, EnableRateLimiting(RateLimits.Public)]
    public Task<IReadOnlyList<KiborHistoryPointDto>> History([FromQuery] int days = 180, [FromQuery] KiborTenor? tenor = null, CancellationToken ct = default) =>
        kibor.GetHistoryAsync(days, tenor, ct);

    [HttpPost("sheets")]
    [Authorize(Policy = Policies.Admin)]
    [ProducesResponseType<KiborSheetDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Publish(PublishKiborSheetRequest request, CancellationToken ct)
    {
        var sheet = await kibor.PublishSheetAsync(request, currentUser.UserId, ct);
        return StatusCode(StatusCodes.Status201Created, sheet);
    }
}
