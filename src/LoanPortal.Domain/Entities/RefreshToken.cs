using LoanPortal.Domain.Common;

namespace LoanPortal.Domain.Entities;

/// <summary>
/// Stateful refresh token (NFR-2.2). Only the SHA-256 hash is stored; the raw value lives
/// in an HttpOnly cookie on the client. Rotation chains are tracked for reuse detection.
/// </summary>
public class RefreshToken : Entity
{
    private RefreshToken() { }

    public RefreshToken(Guid userId, string tokenHash, DateTime expiresAt, string? createdByIp)
    {
        UserId = userId;
        TokenHash = tokenHash;
        ExpiresAt = expiresAt;
        CreatedByIp = createdByIp;
    }

    public Guid UserId { get; private set; }
    public User? User { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public DateTime ExpiresAt { get; private set; }
    public DateTime? RevokedAt { get; private set; }
    public string? ReplacedByTokenHash { get; private set; }
    public string? CreatedByIp { get; private set; }

    public bool IsRevoked => RevokedAt.HasValue;
    public bool IsActive(DateTime nowUtc) => !IsRevoked && ExpiresAt > nowUtc;

    public void Revoke(DateTime nowUtc, string? replacedByTokenHash = null)
    {
        if (IsRevoked) return;
        RevokedAt = nowUtc;
        ReplacedByTokenHash = replacedByTokenHash;
    }
}
