namespace LoanPortal.Infrastructure.Security;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "LoanPortal.API";
    public string Audience { get; set; } = "LoanPortal.Client";
    /// <summary>HMAC-SHA256 signing secret (≥ 32 bytes). Supply via User Secrets / environment variables only.</summary>
    public string SecretKey { get; set; } = string.Empty;
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(SecretKey) || System.Text.Encoding.UTF8.GetByteCount(SecretKey) < 32)
            throw new InvalidOperationException("Jwt:SecretKey must be configured (User Secrets or environment variable) and be at least 32 bytes.");
        if (AccessTokenMinutes is < 1 or > 60) throw new InvalidOperationException("Jwt:AccessTokenMinutes must be between 1 and 60.");
        if (RefreshTokenDays is < 1 or > 30) throw new InvalidOperationException("Jwt:RefreshTokenDays must be between 1 and 30.");
    }
}

/// <summary>Claim names used in issued tokens (short JWT-native names; inbound claim mapping is disabled).</summary>
public static class PortalClaims
{
    public const string UserId = "sub";
    public const string Email = "email";
    public const string Name = "name";
    public const string Role = "role";
}
