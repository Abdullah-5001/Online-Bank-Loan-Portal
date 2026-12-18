using LoanPortal.Application.Abstractions;

namespace LoanPortal.Infrastructure.Security;

/// <summary>bcrypt with work factor 12 (NFR-2.1). Unique salt per hash, embedded in the hash string.</summary>
public sealed class BcryptPasswordHasher : IPasswordHasher
{
    public const int WorkFactor = 12;

    public string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);

    public bool Verify(string password, string hash)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(password, hash);
        }
        catch (Exception)
        {
            return false; // malformed hash: treat as a failed verification
        }
    }
}
