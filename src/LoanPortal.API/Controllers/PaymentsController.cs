using LoanPortal.Application.Features.Payments;
using Microsoft.AspNetCore.Mvc;

namespace LoanPortal.API.Controllers;

/// <summary>UC-14: unified payment log, automatically scoped to the caller's role (FR-5.4).</summary>
[Route("api/v1/payments")]
public sealed class PaymentsController(IPaymentService payments) : ApiControllerBase
{
    [HttpGet]
    public Task<PaymentLedgerDto> Ledger([FromQuery] Guid? applicationId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] string? search, CancellationToken ct) =>
        payments.GetLedgerAsync(applicationId, from, to, search, ct);
}
