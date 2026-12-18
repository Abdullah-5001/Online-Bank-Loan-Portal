using System.Security.Cryptography;
using System.Text;
using LoanPortal.Application.Abstractions;
using LoanPortal.Domain.Entities;
using LoanPortal.Domain.Enums;

namespace LoanPortal.UnitTests.Fakes;

public sealed class FakeClock(DateTime utcNow) : IClock
{
    public DateTime UtcNow { get; set; } = utcNow;
    public DateOnly Today => DateOnly.FromDateTime(UtcNow.AddHours(5));
    public void Advance(TimeSpan by) => UtcNow = UtcNow.Add(by);
}

public sealed class FakeCurrentUser : ICurrentUser
{
    public Guid UserId { get; set; }
    public UserRole Role { get; set; }
    public bool IsAuthenticated => UserId != Guid.Empty;
    public string? IpAddress => "127.0.0.1";

    public FakeCurrentUser As(User user) { UserId = user.Id; Role = user.Role; return this; }
}

/// <summary>Fast, deterministic hasher for tests (bcrypt is deliberately slow).</summary>
public sealed class FakePasswordHasher : IPasswordHasher
{
    public string Hash(string password) => "hash:" + password;
    public bool Verify(string password, string hash) => hash == "hash:" + password;
}

public sealed class FakeTokenService(IClock clock) : ITokenService
{
    public AccessToken CreateAccessToken(User user) => new($"access-{user.Id:N}-{Guid.NewGuid():N}", clock.UtcNow.AddMinutes(15));
    public NewRefreshToken CreateRefreshToken()
    {
        var raw = Guid.NewGuid().ToString("N");
        return new NewRefreshToken(raw, HashRefreshToken(raw), clock.UtcNow.AddDays(7));
    }
    public string HashRefreshToken(string rawToken) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
}

/// <summary>Keeps "encrypted" files in memory; enough to test document flows.</summary>
public sealed class InMemoryDocumentStorage : IDocumentStorage
{
    private readonly Dictionary<string, byte[]> _files = new();
    public int Count => _files.Count;

    public Task<StoredFile> SaveAsync(byte[] plaintext, CancellationToken ct = default)
    {
        var key = Guid.NewGuid().ToString("N") + ".bin";
        lock (_files) _files[key] = plaintext.ToArray();
        return Task.FromResult(new StoredFile(key, "meta", Convert.ToHexString(SHA256.HashData(plaintext)), plaintext.LongLength));
    }

    public Task<byte[]> ReadAsync(string storageKey, string encryptionMetadata, string expectedSha256, CancellationToken ct = default)
    {
        lock (_files) return Task.FromResult(_files[storageKey]);
    }

    public Task DeleteAsync(string storageKey, CancellationToken ct = default)
    {
        lock (_files) _files.Remove(storageKey);
        return Task.CompletedTask;
    }
}
