using LoanPortal.Application.Abstractions;
using LoanPortal.Application.Common;
using LoanPortal.Domain.Entities;
using LoanPortal.Domain.Enums;

namespace LoanPortal.Application.Features.Auth;

public interface IAuthService
{
    Task<UserProfileDto> RegisterCustomerAsync(RegisterCustomerRequest request, CancellationToken ct = default);
    Task<AuthResult> LoginAsync(LoginRequest request, string? ipAddress, CancellationToken ct = default);
    Task<AuthResult> RefreshAsync(string? rawRefreshToken, string? ipAddress, CancellationToken ct = default);
    Task LogoutAsync(string? rawRefreshToken, CancellationToken ct = default);
    Task<UserProfileDto> GetProfileAsync(Guid userId, CancellationToken ct = default);
    Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct = default);
}

/// <summary>UC-01 / UC-02: registration, login with lockout, refresh-token rotation with reuse detection.</summary>
public sealed class AuthService(
    IUserRepository users,
    IRefreshTokenRepository refreshTokens,
    IPasswordHasher hasher,
    ITokenService tokens,
    IUnitOfWork uow,
    IClock clock) : IAuthService
{
    private const string InvalidCredentials = "Invalid email or password.";

    public async Task<UserProfileDto> RegisterCustomerAsync(RegisterCustomerRequest r, CancellationToken ct = default)
    {
        new Validator()
            .Required(r.FullName, "fullName", "Full name", 100)
            .Cnic(r.NationalIdNumber)
            .Email(r.Email)
            .Phone(r.PhoneNumber)
            .Password(r.Password)
            .Required(r.HomeAddress, "homeAddress", "Home address", 250)
            .Required(r.City, "city", "City", 60)
            .Required(r.ResidencyStatus, "residencyStatus", "Residency status", 50)
            .Optional(r.EmployerName, "employerName", "Employer", 150)
            .Optional(r.BusinessName, "businessName", "Business name", 150)
            .Optional(r.BusinessType, "businessType", "Business type", 100)
            .Optional(r.BusinessRegistrationNo, "businessRegistrationNo", "Registration number", 50)
            .ThrowIfInvalid();

        var email = User.NormalizeEmail(r.Email);
        if (await users.EmailExistsAsync(email, ct)) throw new ConflictException("An account with this email already exists. Please sign in.");
        if (await users.NationalIdExistsAsync(r.NationalIdNumber.Trim(), ct)) throw new ConflictException("An account with this CNIC already exists.");

        var user = new User(r.FullName, r.NationalIdNumber, email, r.PhoneNumber, hasher.Hash(r.Password), UserRole.Customer);
        user.SetCreatedAt(clock.UtcNow);
        user.SetCustomerProfile(r.HomeAddress, r.City, r.ResidencyStatus, r.EmployerName, r.BusinessName, r.BusinessType, r.BusinessRegistrationNo);
        users.Add(user);
        await uow.SaveChangesAsync(ct);
        return Map(user);
    }

    public async Task<AuthResult> LoginAsync(LoginRequest r, string? ipAddress, CancellationToken ct = default)
    {
        new Validator().Email(r.Email).Required(r.Password, "password", "Password", 128).ThrowIfInvalid();

        var now = clock.UtcNow;
        var user = await users.GetByEmailAsync(User.NormalizeEmail(r.Email), ct);
        if (user is null)
        {
            hasher.Verify(r.Password, DummyHash); // equalise timing so emails cannot be enumerated
            throw new AuthenticationFailedException(InvalidCredentials);
        }
        if (user.IsLockedOut(now)) throw new AccountLockedException(user.LockoutEndsAt!.Value);

        if (!hasher.Verify(r.Password, user.PasswordHash))
        {
            user.RegisterFailedLogin(now);
            await uow.SaveChangesAsync(ct);
            if (user.IsLockedOut(now)) throw new AccountLockedException(user.LockoutEndsAt!.Value);
            throw new AuthenticationFailedException(InvalidCredentials);
        }
        if (!user.IsActive) throw new ForbiddenException("Your account has been deactivated. Please contact the bank.");

        user.RegisterSuccessfulLogin(now);
        var result = IssueTokens(user, ipAddress);
        await uow.SaveChangesAsync(ct);
        return result;
    }

    public async Task<AuthResult> RefreshAsync(string? rawRefreshToken, string? ipAddress, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken)) throw new AuthenticationFailedException("Your session has expired. Please sign in again.");

        var now = clock.UtcNow;
        var existing = await refreshTokens.GetByHashAsync(tokens.HashRefreshToken(rawRefreshToken), ct)
            ?? throw new AuthenticationFailedException("Your session has expired. Please sign in again.");

        if (existing.IsRevoked)
        {
            if (existing.ReplacedByTokenHash is not null)
            {
                // A token that was already rotated is being replayed = likely theft. Revoke every active session of this user.
                foreach (var t in await refreshTokens.ListActiveForUserAsync(existing.UserId, now, ct)) t.Revoke(now);
                await uow.SaveChangesAsync(ct);
            }
            throw new AuthenticationFailedException("Your session is no longer valid. Please sign in again.");
        }
        if (!existing.IsActive(now)) throw new AuthenticationFailedException("Your session has expired. Please sign in again.");

        var user = existing.User ?? await users.GetByIdAsync(existing.UserId, ct)
            ?? throw new AuthenticationFailedException("Your session has expired. Please sign in again.");
        if (!user.IsActive) throw new ForbiddenException("Your account has been deactivated. Please contact the bank.");

        var result = IssueTokens(user, ipAddress, out var newHash);
        existing.Revoke(now, newHash);
        await uow.SaveChangesAsync(ct);
        return result;
    }

    public async Task LogoutAsync(string? rawRefreshToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken)) return;
        var token = await refreshTokens.GetByHashAsync(tokens.HashRefreshToken(rawRefreshToken), ct);
        if (token is null) return;
        token.Revoke(clock.UtcNow);
        await uow.SaveChangesAsync(ct);
    }

    public async Task<UserProfileDto> GetProfileAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct) ?? throw new NotFoundException("User", userId);
        return Map(user);
    }

    public async Task ChangePasswordAsync(Guid userId, ChangePasswordRequest r, CancellationToken ct = default)
    {
        new Validator().Required(r.CurrentPassword, "currentPassword", "Current password", 128).Password(r.NewPassword, "newPassword").ThrowIfInvalid();
        var user = await users.GetByIdAsync(userId, ct) ?? throw new NotFoundException("User", userId);
        if (!hasher.Verify(r.CurrentPassword, user.PasswordHash))
            throw ValidationException.For("currentPassword", "The current password is incorrect.");

        user.ChangePasswordHash(hasher.Hash(r.NewPassword));
        foreach (var t in await refreshTokens.ListActiveForUserAsync(userId, clock.UtcNow, ct)) t.Revoke(clock.UtcNow);
        await uow.SaveChangesAsync(ct);
    }

    private AuthResult IssueTokens(User user, string? ip) => IssueTokens(user, ip, out _);

    private AuthResult IssueTokens(User user, string? ip, out string refreshHash)
    {
        var access = tokens.CreateAccessToken(user);
        var refresh = tokens.CreateRefreshToken();
        refreshTokens.Add(new RefreshToken(user.Id, refresh.TokenHash, refresh.ExpiresAt, ip));
        refreshHash = refresh.TokenHash;
        return new AuthResult(access.Token, access.ExpiresAt, refresh.RawToken, refresh.ExpiresAt, Map(user));
    }

    internal static UserProfileDto Map(User u) => new(u.Id, u.FullName, u.Email, u.PhoneNumber, u.NationalIdNumber,
        u.Role.ToString(), u.Role.Label(), u.HomeAddress, u.City, u.ResidencyStatus, u.EmployerName, u.BusinessName, u.BusinessType,
        u.CreatedAt, u.LastLoginAt);

    // bcrypt hash of a random string; used only to keep response time constant for unknown emails.
    private const string DummyHash = "$2a$12$C6UzMDM.H6dfI/f/IKcEeO5sJ6Y1Q6p4Zk6qv9mWm5o9pX1uQ1H6e";
}
