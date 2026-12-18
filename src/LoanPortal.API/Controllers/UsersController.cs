using LoanPortal.API.Extensions;
using LoanPortal.Application.Abstractions;
using LoanPortal.Application.Common;
using LoanPortal.Application.Features.Users;
using LoanPortal.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoanPortal.API.Controllers;

/// <summary>UC-03: user and staff management (Administrator only).</summary>
[Route("api/v1/users")]
[Authorize(Policy = Policies.Admin)]
public sealed class UsersController(IUserService users, ICurrentUser currentUser) : ApiControllerBase
{
    [HttpGet]
    public Task<PagedResult<UserSummaryDto>> List([FromQuery] UserRole? role, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        users.ListAsync(role, search, new PageRequest(page, pageSize), ct);

    /// <summary>Active officers with their current review workload (for balanced assignment).</summary>
    [HttpGet("officers")]
    public Task<IReadOnlyList<OfficerWorkloadDto>> Officers(CancellationToken ct) => users.ListOfficersWithWorkloadAsync(ct);

    [HttpPost("staff")]
    [ProducesResponseType<UserSummaryDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateStaff(CreateStaffRequest request, CancellationToken ct)
    {
        var user = await users.CreateStaffAsync(request, ct);
        return StatusCode(StatusCodes.Status201Created, user);
    }

    [HttpPatch("{id:guid}/status")]
    public Task<UserSummaryDto> SetStatus(Guid id, SetUserStatusRequest request, CancellationToken ct) =>
        users.SetStatusAsync(id, request, currentUser.UserId, ct);

    [HttpPatch("{id:guid}/role")]
    public Task<UserSummaryDto> ChangeRole(Guid id, ChangeRoleRequest request, CancellationToken ct) =>
        users.ChangeRoleAsync(id, request, currentUser.UserId, ct);
}
