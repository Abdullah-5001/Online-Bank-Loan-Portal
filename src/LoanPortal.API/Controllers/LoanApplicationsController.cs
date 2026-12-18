using LoanPortal.API.Extensions;
using LoanPortal.Application.Common;
using LoanPortal.Application.Features.Applications;
using LoanPortal.Application.Features.Payments;
using LoanPortal.Application.Features.Products;
using LoanPortal.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoanPortal.API.Controllers;

/// <summary>UC-06 – UC-13: application life-cycle. Authorization is enforced here (roles) and in the use cases (ownership).</summary>
[Route("api/v1/applications")]
public sealed class LoanApplicationsController(ILoanApplicationService applications, IPaymentService payments) : ApiControllerBase
{
    [HttpPost]
    [Authorize(Policy = Policies.Customer)]
    [ProducesResponseType<LoanApplicationDetailDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Submit(SubmitApplicationRequest request, CancellationToken ct)
    {
        var app = await applications.SubmitAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = app.Summary.Id }, app);
    }

    [HttpGet("my")]
    [Authorize(Policy = Policies.Customer)]
    public Task<IReadOnlyList<LoanApplicationSummaryDto>> Mine(CancellationToken ct) => applications.ListMineAsync(ct);

    [HttpGet("assigned")]
    [Authorize(Policy = Policies.Officer)]
    public Task<IReadOnlyList<LoanApplicationSummaryDto>> Assigned(CancellationToken ct) => applications.ListAssignedAsync(ct);

    [HttpGet]
    [Authorize(Policy = Policies.Admin)]
    public Task<PagedResult<LoanApplicationSummaryDto>> List([FromQuery] ApplicationStatus? status, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        applications.ListAllAsync(status, search, new PageRequest(page, pageSize), ct);

    [HttpGet("{id:guid}")]
    public Task<LoanApplicationDetailDto> Get(Guid id, CancellationToken ct) => applications.GetAsync(id, ct);

    [HttpGet("{id:guid}/schedule")]
    public Task<ScheduleDto> Schedule(Guid id, CancellationToken ct) => applications.GetScheduleAsync(id, ct);

    [HttpPost("{id:guid}/assign")]
    [Authorize(Policy = Policies.Admin)]
    public Task<LoanApplicationDetailDto> Assign(Guid id, AssignOfficersRequest request, CancellationToken ct) =>
        applications.AssignOfficersAsync(id, request, ct);

    [HttpPost("{id:guid}/decision")]
    [Authorize(Policy = Policies.Officer)]
    public Task<LoanApplicationDetailDto> Decide(Guid id, OfficerDecisionRequest request, CancellationToken ct) =>
        applications.RecordDecisionAsync(id, request, ct);

    [HttpPost("{id:guid}/resubmit")]
    [Authorize(Policy = Policies.Customer)]
    public Task<LoanApplicationDetailDto> Resubmit(Guid id, ResubmitApplicationRequest request, CancellationToken ct) =>
        applications.ResubmitAsync(id, request, ct);

    [HttpPost("{id:guid}/payments")]
    [Authorize(Policy = Policies.Customer)]
    public Task<LoanApplicationDetailDto> RecordPayment(Guid id, RecordPaymentRequest request, CancellationToken ct) =>
        payments.RecordAsync(id, request, ct);
}
