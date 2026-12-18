using LoanPortal.Application.Abstractions;
using LoanPortal.Application.Common;
using LoanPortal.Application.Features.Auth;
using LoanPortal.Domain.Entities;
using LoanPortal.Domain.Enums;

namespace LoanPortal.Application.Features.Users;

public sealed record UserSummaryDto(Guid Id, string FullName, string Email, string PhoneNumber, string NationalIdNumber,
    string Role, string RoleLabel, bool IsActive, string? City, DateTime CreatedAt, DateTime? LastLoginAt);

public sealed record OfficerWorkloadDto(Guid Id, string FullName, string Email, int ActiveReviews);

public sealed record CreateStaffRequest(string FullName, string NationalIdNumber, string Email, string PhoneNumber, string TemporaryPassword, UserRole Role);

public sealed record SetUserStatusRequest(bool IsActive);
public sealed record ChangeRoleRequest(UserRole Role);

public interface IUserService
{
    Task<PagedResult<UserSummaryDto>> ListAsync(UserRole? role, string? search, PageRequest page, CancellationToken ct = default);
    Task<IReadOnlyList<OfficerWorkloadDto>> ListOfficersWithWorkloadAsync(CancellationToken ct = default);
    Task<UserSummaryDto> CreateStaffAsync(CreateStaffRequest request, CancellationToken ct = default);
    Task<UserSummaryDto> SetStatusAsync(Guid userId, SetUserStatusRequest request, Guid actingAdminId, CancellationToken ct = default);
    Task<UserSummaryDto> ChangeRoleAsync(Guid userId, ChangeRoleRequest request, Guid actingAdminId, CancellationToken ct = default);
}

/// <summary>UC-03: Administrator manages staff accounts, activation and roles.</summary>
public sealed class UserService(
    IUserRepository users,
    IRefreshTokenRepository refreshTokens,
    ILoanApplicationRepository applications,
    IPasswordHasher hasher,
    IUnitOfWork uow,
    IClock clock) : IUserService
{
    public async Task<PagedResult<UserSummaryDto>> ListAsync(UserRole? role, string? search, PageRequest page, CancellationToken ct = default)
    {
        var result = await users.ListAsync(role, search, page, ct);
        return new PagedResult<UserSummaryDto>(result.Items.Select(Map).ToList(), result.Page, result.PageSize, result.TotalCount);
    }

    public async Task<IReadOnlyList<OfficerWorkloadDto>> ListOfficersWithWorkloadAsync(CancellationToken ct = default)
    {
        var officers = await users.ListActiveOfficersAsync(ct);
        var workloads = await applications.GetActiveReviewCountsAsync(ct);
        return officers
            .Select(o => new OfficerWorkloadDto(o.Id, o.FullName, o.Email, workloads.TryGetValue(o.Id, out var n) ? n : 0))
            .OrderBy(o => o.ActiveReviews).ThenBy(o => o.FullName)
            .ToList();
    }

    public async Task<UserSummaryDto> CreateStaffAsync(CreateStaffRequest r, CancellationToken ct = default)
    {
        new Validator()
            .Required(r.FullName, "fullName", "Full name", 100)
            .Cnic(r.NationalIdNumber)
            .Email(r.Email)
            .Phone(r.PhoneNumber)
            .Password(r.TemporaryPassword, "temporaryPassword")
            .Rule(r.Role is UserRole.LoanOfficer or UserRole.Administrator, "role", "Staff accounts must be Loan Officers or Administrators.")
            .ThrowIfInvalid();

        var email = User.NormalizeEmail(r.Email);
        if (await users.EmailExistsAsync(email, ct)) throw new ConflictException("An account with this email already exists.");
        if (await users.NationalIdExistsAsync(r.NationalIdNumber.Trim(), ct)) throw new ConflictException("An account with this CNIC already exists.");

        var user = new User(r.FullName, r.NationalIdNumber, email, r.PhoneNumber, hasher.Hash(r.TemporaryPassword), r.Role);
        user.SetCreatedAt(clock.UtcNow);
        users.Add(user);
        await uow.SaveChangesAsync(ct);
        return Map(user);
    }

    public async Task<UserSummaryDto> SetStatusAsync(Guid userId, SetUserStatusRequest r, Guid actingAdminId, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct) ?? throw new NotFoundException("User", userId);
        if (!r.IsActive)
        {
            if (user.Id == actingAdminId) throw new ConflictException("You cannot deactivate your own account.");
            if (user.Role == UserRole.Administrator && user.IsActive && await users.CountActiveAdministratorsAsync(ct) <= 1)
                throw new ConflictException("The last active Bank Administrator cannot be deactivated.");
            user.Deactivate();
            await RevokeSessionsAsync(user.Id, ct);
        }
        else
        {
            user.Activate();
        }
        await uow.SaveChangesAsync(ct);
        return Map(user);
    }

    public async Task<UserSummaryDto> ChangeRoleAsync(Guid userId, ChangeRoleRequest r, Guid actingAdminId, CancellationToken ct = default)
    {
        new Validator().Defined(r.Role, "role", "role").ThrowIfInvalid();
        var user = await users.GetByIdAsync(userId, ct) ?? throw new NotFoundException("User", userId);
        if (user.Id == actingAdminId) throw new ConflictException("You cannot change your own role.");
        if (user.Role == UserRole.Administrator && r.Role != UserRole.Administrator && user.IsActive && await users.CountActiveAdministratorsAsync(ct) <= 1)
            throw new ConflictException("The last active Bank Administrator must keep the Administrator role.");

        user.ChangeRole(r.Role);
        await RevokeSessionsAsync(user.Id, ct); // role claims in existing tokens are now stale
        await uow.SaveChangesAsync(ct);
        return Map(user);
    }

    private async Task RevokeSessionsAsync(Guid userId, CancellationToken ct)
    {
        foreach (var t in await refreshTokens.ListActiveForUserAsync(userId, clock.UtcNow, ct)) t.Revoke(clock.UtcNow);
    }

    private static UserSummaryDto Map(User u) => new(u.Id, u.FullName, u.Email, u.PhoneNumber, u.NationalIdNumber,
        u.Role.ToString(), u.Role.Label(), u.IsActive, u.City, u.CreatedAt, u.LastLoginAt);
}
