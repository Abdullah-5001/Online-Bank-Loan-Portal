namespace LoanPortal.Application.Features.Auth;

public sealed record RegisterCustomerRequest(
    string FullName,
    string NationalIdNumber,
    string Email,
    string PhoneNumber,
    string Password,
    string HomeAddress,
    string City,
    string ResidencyStatus,
    string? EmployerName,
    string? BusinessName,
    string? BusinessType,
    string? BusinessRegistrationNo);

public sealed record LoginRequest(string Email, string Password);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record UserProfileDto(
    Guid Id,
    string FullName,
    string Email,
    string PhoneNumber,
    string NationalIdNumber,
    string Role,
    string RoleLabel,
    string? HomeAddress,
    string? City,
    string? ResidencyStatus,
    string? EmployerName,
    string? BusinessName,
    string? BusinessType,
    DateTime CreatedAt,
    DateTime? LastLoginAt);

/// <summary>Result of login/refresh. <see cref="RefreshToken"/> is written to an HttpOnly cookie by the API and never serialised to JSON.</summary>
public sealed record AuthResult(string AccessToken, DateTime AccessTokenExpiresAt, string RefreshToken, DateTime RefreshTokenExpiresAt, UserProfileDto User);
