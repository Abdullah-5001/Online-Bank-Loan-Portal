using System.Security.Cryptography;
using System.Text;
using LoanPortal.Application.Abstractions;
using LoanPortal.Domain.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace LoanPortal.Infrastructure.Security;

/// <summary>15-minute HMAC-SHA256 access tokens and 64-byte CSPRNG refresh tokens (NFR-2.2).</summary>
public sealed class JwtTokenService(IOptions<JwtOptions> options, IClock clock) : ITokenService
{
    private readonly JwtOptions _options = options.Value;
    private readonly JsonWebTokenHandler _handler = new();

    public AccessToken CreateAccessToken(User user)
    {
        var now = clock.UtcNow;
        var expires = now.AddMinutes(_options.AccessTokenMinutes);
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            Claims = new Dictionary<string, object>
            {
                [PortalClaims.UserId] = user.Id.ToString(),
                [PortalClaims.Email] = user.Email,
                [PortalClaims.Name] = user.FullName,
                [PortalClaims.Role] = user.Role.ToString(),
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString("N")
            },
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SecretKey)), SecurityAlgorithms.HmacSha256)
        };
        return new AccessToken(_handler.CreateToken(descriptor), expires);
    }

    public NewRefreshToken CreateRefreshToken()
    {
        var raw = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(64));
        return new NewRefreshToken(raw, HashRefreshToken(raw), clock.UtcNow.AddDays(_options.RefreshTokenDays));
    }

    /// <summary>Only the SHA-256 hash is persisted, so a database leak does not expose usable tokens.</summary>
    public string HashRefreshToken(string rawToken) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
}
