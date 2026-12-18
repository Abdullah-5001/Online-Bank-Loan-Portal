using System.Text;
using System.Threading.RateLimiting;
using LoanPortal.API.Services;
using LoanPortal.Application.Abstractions;
using LoanPortal.Application.Features.Applications;
using LoanPortal.Application.Features.Auth;
using LoanPortal.Application.Features.Dashboard;
using LoanPortal.Application.Features.Documents;
using LoanPortal.Application.Features.Eligibility;
using LoanPortal.Application.Features.Kibor;
using LoanPortal.Application.Features.Payments;
using LoanPortal.Application.Features.Products;
using LoanPortal.Application.Features.Users;
using LoanPortal.Domain.Enums;
using LoanPortal.Domain.Services;
using LoanPortal.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace LoanPortal.API.Extensions;

public static class Policies
{
    public const string Customer = nameof(Customer);
    public const string Officer = nameof(Officer);
    public const string Admin = nameof(Admin);
    public const string Staff = nameof(Staff);
}

public static class RateLimits
{
    public const string Auth = "auth";
    public const string Public = "public";
}

public static class ServiceCollectionExtensions
{
    /// <summary>Registers application use cases (Clean Architecture "Application" layer).</summary>
    public static IServiceCollection AddApplicationLayer(this IServiceCollection services, IConfiguration configuration)
    {
        var policy = configuration.GetSection("LendingPolicy").Get<LendingPolicy>() ?? new LendingPolicy();
        if (policy.MaxDebtBurdenRatio is <= 0 or > 0.5m)
            throw new InvalidOperationException("LendingPolicy:MaxDebtBurdenRatio must be greater than 0 and not exceed the 50% SBP cap.");
        services.AddSingleton(policy);

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IKiborService, KiborService>();
        services.AddScoped<ILoanProductService, LoanProductService>();
        services.AddScoped<IEligibilityService, EligibilityService>();
        services.AddScoped<ILoanApplicationService, LoanApplicationService>();
        services.AddScoped<IDocumentService, DocumentService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IDashboardService, DashboardService>();
        return services;
    }

    /// <summary>JWT bearer validation (zero clock skew), role policies, secure-by-default fallback policy.</summary>
    public static IServiceCollection AddPortalSecurity(this IServiceCollection services, IConfiguration configuration)
    {
        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        jwt.Validate();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(o =>
            {
                o.MapInboundClaims = false;
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SecretKey)),
                    ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
                    NameClaimType = PortalClaims.Name,
                    RoleClaimType = PortalClaims.Role,
                    ClockSkew = TimeSpan.Zero // NFR-2.2: exactly 15 minutes, no 5-minute grace period
                };
                o.Events = new JwtBearerEvents
                {
                    // Deactivated users or changed roles lose access immediately, not after token expiry.
                    OnTokenValidated = async ctx =>
                    {
                        var users = ctx.HttpContext.RequestServices.GetRequiredService<IUserRepository>();
                        var id = Guid.TryParse(ctx.Principal?.FindFirst(PortalClaims.UserId)?.Value, out var g) ? g : Guid.Empty;
                        var user = id == Guid.Empty ? null : await users.GetByIdAsync(id, ctx.HttpContext.RequestAborted);
                        if (user is null || !user.IsActive || user.Role.ToString() != ctx.Principal?.FindFirst(PortalClaims.Role)?.Value)
                            ctx.Fail("The account is inactive or its role has changed.");
                    }
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.Customer, p => p.RequireRole(nameof(UserRole.Customer)))
            .AddPolicy(Policies.Officer, p => p.RequireRole(nameof(UserRole.LoanOfficer)))
            .AddPolicy(Policies.Admin, p => p.RequireRole(nameof(UserRole.Administrator)))
            .AddPolicy(Policies.Staff, p => p.RequireRole(nameof(UserRole.LoanOfficer), nameof(UserRole.Administrator)))
            // Every endpoint requires a signed-in user unless it is explicitly marked [AllowAnonymous].
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        return services;
    }

    /// <summary>Brute-force and abuse protection (OWASP A07).</summary>
    public static IServiceCollection AddPortalRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(RateLimits.Auth, ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            o.AddPolicy(RateLimits.Public, ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            o.OnRejected = async (ctx, ct) =>
            {
                ctx.HttpContext.Response.ContentType = "application/problem+json";
                await ctx.HttpContext.Response.WriteAsJsonAsync(new
                {
                    status = 429,
                    title = "Too many requests",
                    detail = "You have made too many requests. Please wait a minute and try again."
                }, ct);
            };
        });
        return services;
    }
}
