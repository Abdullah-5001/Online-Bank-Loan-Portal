using LoanPortal.Application.Abstractions;
using LoanPortal.Domain.Enums;
using LoanPortal.Infrastructure.Security;

namespace LoanPortal.API.Services;

/// <summary>Resolves the caller from the validated JWT ("sub" and "role" claims).</summary>
public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private HttpContext? Context => accessor.HttpContext;

    public bool IsAuthenticated => Context?.User.Identity?.IsAuthenticated == true;

    public Guid UserId => Guid.TryParse(Context?.User.FindFirst(PortalClaims.UserId)?.Value, out var id) ? id : Guid.Empty;

    public UserRole Role => Enum.TryParse<UserRole>(Context?.User.FindFirst(PortalClaims.Role)?.Value, out var role) ? role : 0;

    public string? IpAddress => Context?.Connection.RemoteIpAddress?.ToString();
}
