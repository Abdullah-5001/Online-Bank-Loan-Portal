using LoanPortal.Application.Abstractions;
using LoanPortal.Infrastructure.Persistence;
using LoanPortal.Infrastructure.Persistence.Repositories;
using LoanPortal.Infrastructure.Security;
using LoanPortal.Infrastructure.Seeding;
using LoanPortal.Infrastructure.Storage;
using LoanPortal.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace LoanPortal.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var connectionString = PostgresConnectionStringHelper.ResolveConnectionString(configuration);

        services.AddDbContext<AppDbContext>(o => o.UseNpgsql(connectionString, npgsql =>
        {
            npgsql.EnableRetryOnFailure(3);
            npgsql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
        }));

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IKiborRateRepository, KiborRateRepository>();
        services.AddScoped<ILoanProductRepository, LoanProductRepository>();
        services.AddScoped<ILoanApplicationRepository, LoanApplicationRepository>();
        services.AddScoped<IDocumentRepository, DocumentRepository>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();

        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", timeout: TimeSpan.FromSeconds(5));
        services.AddSecurityAndStorage(configuration, environment);
        services.AddScoped<SeedDataFactory>();
        services.AddScoped<IDatabaseInitializer, DatabaseInitializer>();
        return services;
    }

    /// <summary>Crypto, token and clock services (independent of the database provider).</summary>
    public static IServiceCollection AddSecurityAndStorage(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddOptions<JwtOptions>().Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(o => { o.Validate(); return true; }).ValidateOnStart();
        services.AddOptions<DocumentStorageOptions>().Bind(configuration.GetSection(DocumentStorageOptions.SectionName))
            .Validate(o => { o.GetKey(); return true; }).ValidateOnStart();

        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<IDocumentStorage>(sp =>
            new AesGcmDocumentStorage(sp.GetRequiredService<IOptions<DocumentStorageOptions>>(), environment.ContentRootPath));
        return services;
    }
}
