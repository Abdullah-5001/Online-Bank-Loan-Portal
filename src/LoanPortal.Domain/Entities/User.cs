using LoanPortal.Domain.Common;
using LoanPortal.Domain.Enums;

namespace LoanPortal.Domain.Entities;

/// <summary>Customer, Loan Officer or Bank Administrator (FR-1.1 – FR-1.3).</summary>
public class User : Entity
{
    public const int MaxFailedLogins = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private User() { } // EF Core

    public User(string fullName, string nationalIdNumber, string email, string phoneNumber, string passwordHash, UserRole role)
    {
        FullName = fullName.Trim();
        NationalIdNumber = nationalIdNumber.Trim();
        Email = NormalizeEmail(email);
        PhoneNumber = phoneNumber.Trim();
        PasswordHash = passwordHash;
        Role = role;
        IsActive = true;
    }

    public string FullName { get; private set; } = string.Empty;
    public string NationalIdNumber { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string PhoneNumber { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public UserRole Role { get; private set; }
    public bool IsActive { get; private set; }

    // Home / residency profile (UC-01 step 2)
    public string? HomeAddress { get; private set; }
    public string? City { get; private set; }
    public string? ResidencyStatus { get; private set; }

    // Employment / business profile (UC-01 step 3, optional)
    public string? EmployerName { get; private set; }
    public string? BusinessName { get; private set; }
    public string? BusinessType { get; private set; }
    public string? BusinessRegistrationNo { get; private set; }

    // Brute-force protection
    public int FailedLoginCount { get; private set; }
    public DateTime? LockoutEndsAt { get; private set; }
    public DateTime? LastLoginAt { get; private set; }

    public ICollection<RefreshToken> RefreshTokens { get; private set; } = new List<RefreshToken>();

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    public void SetCustomerProfile(string? homeAddress, string? city, string? residencyStatus, string? employerName,
        string? businessName, string? businessType, string? businessRegistrationNo)
    {
        HomeAddress = Clean(homeAddress);
        City = Clean(city);
        ResidencyStatus = Clean(residencyStatus);
        EmployerName = Clean(employerName);
        BusinessName = Clean(businessName);
        BusinessType = Clean(businessType);
        BusinessRegistrationNo = Clean(businessRegistrationNo);
    }

    public bool IsLockedOut(DateTime nowUtc) => LockoutEndsAt.HasValue && LockoutEndsAt.Value > nowUtc;

    public void RegisterFailedLogin(DateTime nowUtc)
    {
        FailedLoginCount++;
        if (FailedLoginCount >= MaxFailedLogins)
        {
            LockoutEndsAt = nowUtc.Add(LockoutDuration);
            FailedLoginCount = 0;
        }
    }

    public void RegisterSuccessfulLogin(DateTime nowUtc)
    {
        FailedLoginCount = 0;
        LockoutEndsAt = null;
        LastLoginAt = nowUtc;
    }

    public void Activate() => IsActive = true;
    public void Deactivate() => IsActive = false;
    public void ChangeRole(UserRole role) => Role = role;
    public void ChangePasswordHash(string passwordHash) => PasswordHash = passwordHash;

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
