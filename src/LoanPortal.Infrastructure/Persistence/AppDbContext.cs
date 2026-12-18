using LoanPortal.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LoanPortal.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public const string ReferenceSequence = "LoanReferenceNumbers";

    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<KiborRate> KiborRates => Set<KiborRate>();
    public DbSet<LoanProduct> LoanProducts => Set<LoanProduct>();
    public DbSet<LoanApplication> LoanApplications => Set<LoanApplication>();
    public DbSet<OfficerAssignment> OfficerAssignments => Set<OfficerAssignment>();
    public DbSet<EncryptedDocument> Documents => Set<EncryptedDocument>();
    public DbSet<PaymentLog> PaymentLogs => Set<PaymentLog>();
    public DbSet<ApplicationEvent> ApplicationEvents => Set<ApplicationEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<int>(ReferenceSequence).StartsAt(100001).IncrementsBy(1);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // Banking precision by default: every decimal is DECIMAL(18,2) unless configured otherwise (rates use 9,4).
        builder.Properties<decimal>().HavePrecision(18, 2);
    }
}
