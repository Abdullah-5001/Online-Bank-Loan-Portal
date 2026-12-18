using LoanPortal.Domain.Entities;
using LoanPortal.Domain.Enums;

namespace LoanPortal.Application.Abstractions;

/// <summary>Testable source of "now" (all times UTC).</summary>
public interface IClock
{
    DateTime UtcNow { get; }
    /// <summary>Current business date in Pakistan Standard Time (UTC+5) — used for date-only rules such as payment and KIBOR dates.</summary>
    DateOnly Today { get; }
}

/// <summary>The authenticated caller, resolved from the JWT by the API layer.</summary>
public interface ICurrentUser
{
    Guid UserId { get; }
    UserRole Role { get; }
    bool IsAuthenticated { get; }
    string? IpAddress { get; }
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}

public sealed record AccessToken(string Token, DateTime ExpiresAt);
public sealed record NewRefreshToken(string RawToken, string TokenHash, DateTime ExpiresAt);

public interface ITokenService
{
    AccessToken CreateAccessToken(User user);
    NewRefreshToken CreateRefreshToken();
    string HashRefreshToken(string rawToken);
}

public sealed record StoredFile(string StorageKey, string EncryptionMetadata, string Sha256, long SizeBytes);

/// <summary>Encrypted-at-rest file store (AES-256-GCM in Infrastructure).</summary>
public interface IDocumentStorage
{
    Task<StoredFile> SaveAsync(byte[] plaintext, CancellationToken ct = default);
    Task<byte[]> ReadAsync(string storageKey, string encryptionMetadata, string expectedSha256, CancellationToken ct = default);
    Task DeleteAsync(string storageKey, CancellationToken ct = default);
}
