using LoanPortal.API.Extensions;
using LoanPortal.Application.Features.Products;
using LoanPortal.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LoanPortal.API.Controllers;

/// <summary>UC-04 / UC-05: KIBOR-linked loan product catalog.</summary>
[Route("api/v1/products")]
public sealed class LoanProductsController(ILoanProductService products) : ApiControllerBase
{
    [HttpGet]
    [AllowAnonymous, EnableRateLimiting(RateLimits.Public)]
    public Task<IReadOnlyList<LoanProductDto>> List([FromQuery] bool includeInactive = false, CancellationToken ct = default) =>
        products.ListAsync(includeInactive && IsAdmin, ct);

    [HttpGet("{id:guid}")]
    [AllowAnonymous, EnableRateLimiting(RateLimits.Public)]
    public Task<LoanProductDto> Get(Guid id, CancellationToken ct) => products.GetAsync(id, IsAdmin, ct);

    /// <summary>Month-by-month amortization schedule at today's KIBOR + spread.</summary>
    [HttpGet("{id:guid}/schedule")]
    [AllowAnonymous, EnableRateLimiting(RateLimits.Public)]
    public Task<ScheduleDto> Schedule(Guid id, [FromQuery] decimal amount, [FromQuery] int tenureMonths, CancellationToken ct) =>
        products.QuoteScheduleAsync(id, amount, tenureMonths, ct);

    [HttpPost]
    [Authorize(Policy = Policies.Admin)]
    [ProducesResponseType<LoanProductDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(SaveLoanProductRequest request, CancellationToken ct)
    {
        var product = await products.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = product.Id }, product);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.Admin)]
    public Task<LoanProductDto> Update(Guid id, SaveLoanProductRequest request, CancellationToken ct) => products.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.Admin)]
    public Task<DeleteProductResult> Delete(Guid id, CancellationToken ct) => products.DeleteAsync(id, ct);

    private bool IsAdmin => User.IsInRole(nameof(UserRole.Administrator));
}
