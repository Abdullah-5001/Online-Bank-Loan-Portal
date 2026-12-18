using LoanPortal.Application.Abstractions;
using LoanPortal.Domain.Entities;
using LoanPortal.Domain.Enums;
using LoanPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LoanPortal.Infrastructure.Seeding;

/// <param name="SeedDemoData">Demo customers, staff and applications (Development only).</param>
/// <param name="AdminEmail">Optional bootstrap administrator created when no administrator exists.</param>
public sealed record DatabaseInitOptions(bool SeedDemoData, string? AdminEmail = null, string? AdminPassword = null);

public interface IDatabaseInitializer
{
    Task InitializeAsync(DatabaseInitOptions options, CancellationToken ct = default);
}

/// <summary>
/// Creates the schema (migrations when present, otherwise EnsureCreated) and guarantees that the
/// reference data the public site depends on — loan products and a KIBOR rate sheet — always exists,
/// in every environment. Demo users and applications are added only when requested.
/// </summary>
public sealed class DatabaseInitializer(AppDbContext db, SeedDataFactory factory, IPasswordHasher hasher, IClock clock, ILogger<DatabaseInitializer> logger) : IDatabaseInitializer
{
    public async Task InitializeAsync(DatabaseInitOptions options, CancellationToken ct = default)
    {
        if (db.Database.GetMigrations().Any())
            await db.Database.MigrateAsync(ct);
        else
            await db.Database.EnsureCreatedAsync(ct);

        var now = clock.UtcNow;
        var hasUsers = await db.Users.AnyAsync(ct);
        var hasProducts = await db.LoanProducts.AnyAsync(ct);
        var hasKibor = await db.KiborRates.AnyAsync(ct);

        if (options.SeedDemoData && !hasUsers && !hasProducts)
        {
            logger.LogInformation("Seeding demonstration data (users, KIBOR history, products, applications)...");
            var data = await factory.CreateAsync(now, ct);
            db.Users.AddRange(data.Users);
            if (!hasKibor) db.KiborRates.AddRange(data.KiborRates);
            db.LoanProducts.AddRange(data.Products);
            db.LoanApplications.AddRange(data.Applications);
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Seeded {Users} users, {Products} products, {Applications} applications and {Rates} KIBOR rates.",
                data.Users.Count, data.Products.Count, data.Applications.Count, data.KiborRates.Count);
            hasProducts = hasKibor = true;
        }

        if (!hasProducts)
        {
            db.LoanProducts.AddRange(SeedDataFactory.CreateProducts(now));
            logger.LogInformation("Seeded the six standard loan products.");
        }
        if (!hasKibor)
        {
            db.KiborRates.AddRange(SeedDataFactory.BuildKiborHistory(now));
            logger.LogWarning("No KIBOR sheet found: seeded an illustrative rate history. Publish the official SBP sheet from Admin > KIBOR rates.");
        }

        if (!string.IsNullOrWhiteSpace(options.AdminEmail) && !string.IsNullOrWhiteSpace(options.AdminPassword)
            && !await db.Users.AnyAsync(u => u.Role == UserRole.Administrator, ct))
        {
            var admin = new User("Bank Administrator", "00000-0000000-0", options.AdminEmail, "+923000000000", hasher.Hash(options.AdminPassword), UserRole.Administrator);
            admin.SetCreatedAt(now);
            db.Users.Add(admin);
            logger.LogInformation("Created bootstrap administrator {Email}.", admin.Email);
        }

        await db.SaveChangesAsync(ct);

        var latest = await db.KiborRates.MaxAsync(r => (DateOnly?)r.EffectiveDate, ct);
        if (latest.HasValue && latest.Value < clock.Today.AddDays(-7))
            logger.LogWarning("The latest KIBOR sheet is dated {Date:yyyy-MM-dd}. Publish a current sheet so new applications are priced correctly.", latest.Value);
    }
}
