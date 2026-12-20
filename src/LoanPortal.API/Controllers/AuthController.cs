using LoanPortal.API.Extensions;
using LoanPortal.Application.Abstractions;
using LoanPortal.Application.Features.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LoanPortal.API.Controllers;

/// <summary>UC-01 / UC-02: registration, login, silent refresh and logout.</summary>
[Route("api/v1/auth")]
public sealed class AuthController(IAuthService auth, ICurrentUser currentUser, IHostEnvironment environment) : ApiControllerBase
{
    public const string RefreshCookie = "lp_rt";

    public sealed record AuthResponse(string AccessToken, DateTime AccessTokenExpiresAt, UserProfileDto User);

    [HttpPost("register")]
    [AllowAnonymous, EnableRateLimiting(RateLimits.Auth)]
    [ProducesResponseType<UserProfileDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Register(RegisterCustomerRequest request, CancellationToken ct)
    {
        var user = await auth.RegisterCustomerAsync(request, ct);
        return CreatedAtAction(nameof(Me), null, user);
    }

    [HttpPost("login")]
    [AllowAnonymous, EnableRateLimiting(RateLimits.Auth)]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var result = await auth.LoginAsync(request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return Issue(result);
    }

    /// <summary>Rotates the HttpOnly refresh cookie and returns a new 15-minute access token.</summary>
    [HttpPost("refresh")]
    [AllowAnonymous, EnableRateLimiting(RateLimits.Public)]
    public async Task<ActionResult<AuthResponse>> Refresh(CancellationToken ct)
    {
        try
        {
            var result = await auth.RefreshAsync(Request.Cookies[RefreshCookie], HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
            return Issue(result);
        }
        catch
        {
            Response.Cookies.Delete(RefreshCookie, CookieOptions(DateTime.UnixEpoch));
            throw;
        }
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await auth.LogoutAsync(Request.Cookies[RefreshCookie], ct);
        Response.Cookies.Delete(RefreshCookie, CookieOptions(DateTime.UnixEpoch));
        return NoContent();
    }

    [HttpGet("me")]
    public Task<UserProfileDto> Me(CancellationToken ct) => auth.GetProfileAsync(currentUser.UserId, ct);

    [HttpPost("change-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await auth.ChangePasswordAsync(currentUser.UserId, request, ct);
        Response.Cookies.Delete(RefreshCookie, CookieOptions(DateTime.UnixEpoch));
        return NoContent();
    }

    private ActionResult<AuthResponse> Issue(AuthResult result)
    {
        Response.Cookies.Append(RefreshCookie, result.RefreshToken, CookieOptions(result.RefreshTokenExpiresAt));
        Response.Headers.CacheControl = "no-store";
        return Ok(new AuthResponse(result.AccessToken, result.AccessTokenExpiresAt, result.User));
    }

    /// <summary>HttpOnly + SameSite=Strict: the refresh token is invisible to JavaScript (XSS) and not sent cross-site (CSRF).</summary>
    private CookieOptions CookieOptions(DateTime expires) => new()
    {
        HttpOnly = true,
        Secure = Request.IsHttps || !environment.IsDevelopment(),
        SameSite = SameSiteMode.Strict,
        Path = "/api/v1/auth",
        Expires = expires,
        IsEssential = true
    };
}
