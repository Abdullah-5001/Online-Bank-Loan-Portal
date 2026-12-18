using System.Security.Cryptography;
using LoanPortal.Application.Abstractions;
using LoanPortal.Application.Common;
using LoanPortal.Domain.Entities;
using LoanPortal.Domain.Enums;
using LoanPortal.Domain.Services;
using LoanPortal.Infrastructure;
using LoanPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace LoanPortal.UnitTests.Infrastructure;

public class NeonDatabaseConnectionTests
{
    private sealed class TestHostEnvironment(string contentRootPath) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "LoanPortal.UnitTests";
        public string ContentRootPath { get; set; } = contentRootPath;
        public IFileProvider ContentRootFileProvider { get; set; } = new PhysicalFileProvider(contentRootPath);
    }

    private static (ServiceProvider Provider, IConfiguration Config) BuildNeonServices(bool preferUnpooled = false)
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "LoanPortalTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        var configBuilder = new ConfigurationBuilder()
            .AddNeonDotEnv(Directory.GetCurrentDirectory())
            .AddEnvironmentVariables()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:SecretKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)),
                ["DocumentStorage:EncryptionKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
                ["DocumentStorage:Path"] = Path.Combine(tempRoot, "docs")
            });

        var config = configBuilder.Build();
        if (preferUnpooled && !string.IsNullOrWhiteSpace(config["DATABASE_URL_UNPOOLED"]))
        {
            config = new ConfigurationBuilder()
                .AddConfiguration(config)
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = config["DATABASE_URL_UNPOOLED"]
                })
                .Build();
        }

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(config, new TestHostEnvironment(tempRoot));
        return (services.BuildServiceProvider(), config);
    }

    [Fact]
    public async Task Neon_pooled_connection_and_health_check_succeed()
    {
        var (sp, _) = BuildNeonServices();
        await using (sp)
        {
            using var scope = sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.True(db.Database.IsNpgsql());
            Assert.True(await db.Database.CanConnectAsync());

            var health = await scope.ServiceProvider.GetRequiredService<HealthCheckService>().CheckHealthAsync();
            Assert.Equal(HealthStatus.Healthy, health.Status);
            Assert.Equal(HealthStatus.Healthy, health.Entries["database"].Status);
        }
    }

    [Fact]
    public async Task Neon_unpooled_connection_responds_with_postgresql_version()
    {
        var (sp, _) = BuildNeonServices(preferUnpooled: true);
        await using (sp)
        {
            using var scope = sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var conn = (NpgsqlConnection)db.Database.GetDbConnection();
            await conn.OpenAsync();

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT current_database(), version()";
            await using var reader = await cmd.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            var databaseName = reader.GetString(0);
            var serverVersion = reader.GetString(1);

            Assert.False(string.IsNullOrWhiteSpace(databaseName));
            Assert.Contains("PostgreSQL", serverVersion, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Neon_database_has_applied_ef_core_migrations_tables_and_sequence()
    {
        var (sp, _) = BuildNeonServices();
        await using (sp)
        {
            using var scope = sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var pending = await db.Database.GetPendingMigrationsAsync();
            Assert.Empty(pending);

            var applied = (await db.Database.GetAppliedMigrationsAsync()).ToList();
            Assert.NotEmpty(applied);

            var conn = (NpgsqlConnection)db.Database.GetDbConnection();
            await conn.OpenAsync();

            await using var tableCmd = conn.CreateCommand();
            tableCmd.CommandText = """
                SELECT table_name
                FROM information_schema.tables
                WHERE table_schema = 'public' AND table_type = 'BASE TABLE'
                """;
            var tables = new HashSet<string>(StringComparer.Ordinal);
            await using (var reader = await tableCmd.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                    tables.Add(reader.GetString(0));
            }

            foreach (var expected in new[]
            {
                "__EFMigrationsHistory",
                "Users",
                "RefreshTokens",
                "KiborRates",
                "LoanProducts",
                "LoanApplications",
                "OfficerAssignments",
                "Documents",
                "PaymentLogs",
                "ApplicationEvents"
            })
            {
                Assert.Contains(expected, tables);
            }

            await using var seqCmd = conn.CreateCommand();
            seqCmd.CommandText = """
                SELECT COUNT(*)
                FROM information_schema.sequences
                WHERE sequence_schema = 'public' AND sequence_name = @name
                """;
            seqCmd.Parameters.AddWithValue("name", AppDbContext.ReferenceSequence);
            var seqCount = Convert.ToInt32(await seqCmd.ExecuteScalarAsync());
            Assert.Equal(1, seqCount);
        }
    }

    [Fact]
    public async Task Neon_ef_core_repositories_sequence_unique_constraints_and_xmin_work_in_transaction()
    {
        var (sp, _) = BuildNeonServices();
        await using (sp)
        {
            using var scope = sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
            var products = scope.ServiceProvider.GetRequiredService<ILoanProductRepository>();
            var kibor = scope.ServiceProvider.GetRequiredService<IKiborRateRepository>();
            var docs = scope.ServiceProvider.GetRequiredService<IDocumentRepository>();
            var apps = scope.ServiceProvider.GetRequiredService<ILoanApplicationRepository>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

            await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync();
                try
                {
                    var now = DateTime.UtcNow;
                    var today = DateOnly.FromDateTime(now);
                    var suffix = Guid.NewGuid().ToString("N")[..8];
                    var email = $"neon-conn-test-{suffix}@example.com";
                    var cnic = $"35202-{Random.Shared.Next(1000000, 9999999)}-1";

                    var customer = new User("Neon Connection Test", cnic, email, "+923001234567", hasher.Hash("TestPass!123"), UserRole.Customer);
                    var officer1 = new User("Officer One", $"35202-{Random.Shared.Next(1000000, 9999999)}-2", $"o1-{suffix}@example.com", "+923001234568", hasher.Hash("TestPass!123"), UserRole.LoanOfficer);
                    var officer2 = new User("Officer Two", $"35202-{Random.Shared.Next(1000000, 9999999)}-3", $"o2-{suffix}@example.com", "+923001234569", hasher.Hash("TestPass!123"), UserRole.LoanOfficer);
                    var admin = new User("Admin Test", $"35202-{Random.Shared.Next(1000000, 9999999)}-4", $"admin-{suffix}@example.com", "+923001234560", hasher.Hash("TestPass!123"), UserRole.Administrator);
                    users.Add(customer);
                    users.Add(officer1);
                    users.Add(officer2);
                    users.Add(admin);

                    var product = new LoanProduct("Test Auto Finance", "Car loan", LoanCategory.Car, KiborTenor.OneYear, 3.50m, 300_000m, 7_500_000m, 12, 60, 1.00m);
                    products.Add(product);

                    var rate = new KiborRate(KiborTenor.OneYear, 10.75m, 11.00m, today, "Test", admin.Id);
                    kibor.AddRange(new[] { rate });

                    var idDoc = new EncryptedDocument(customer.Id, DocumentType.IdentityCard, "cnic.pdf", "application/pdf", 1024, $"{suffix}-1.bin", "meta", new string('A', 64), now);
                    var slipDoc = new EncryptedDocument(customer.Id, DocumentType.SalarySlip, "slip.pdf", "application/pdf", 1024, $"{suffix}-2.bin", "meta", new string('B', 64), now);
                    docs.Add(idDoc);
                    docs.Add(slipDoc);

                    await uow.SaveChangesAsync();

                    var fetched = await users.GetByEmailAsync(email);
                    Assert.NotNull(fetched);
                    Assert.Equal(customer.Id, fetched.Id);

                    // Verify Postgres unique violation (23505) translates into ConflictException via UnitOfWork.
                    await tx.CreateSavepointAsync("before_duplicate_user");
                    var duplicate = new User("Duplicate Email", $"35202-{Random.Shared.Next(1000000, 9999999)}-5", email, "+923001234561", hasher.Hash("TestPass!123"), UserRole.Customer);
                    users.Add(duplicate);
                    await Assert.ThrowsAsync<ConflictException>(() => uow.SaveChangesAsync());
                    await tx.RollbackToSavepointAsync("before_duplicate_user");
                    db.ChangeTracker.Clear();

                    // Verify PostgreSQL sequence nextval('"LoanReferenceNumbers"') works.
                    var ref1 = await apps.NextReferenceNumberAsync(2026);
                    var ref2 = await apps.NextReferenceNumberAsync(2026);
                    Assert.StartsWith("LN-2026-", ref1);
                    Assert.StartsWith("LN-2026-", ref2);
                    Assert.NotEqual(ref1, ref2);

                    // Verify LoanApplication persistence + PostgreSQL xmin concurrency token.
                    var policy = new LendingPolicy();
                    var trackedCustomer = (await users.GetByIdAsync(customer.Id))!;
                    var trackedProduct = (await products.GetByIdAsync(product.Id))!;
                    var trackedDocs = await docs.GetUnattachedAsync(new[] { idDoc.Id, slipDoc.Id }, customer.Id);
                    var annualRate = trackedProduct.PriceWith(rate.Offer);
                    var eligibility = EligibilityCalculator.Assess(new EligibilityInput(300_000m, 0m, 0m, 2_000_000m, 48, annualRate, trackedProduct.MinAmount, trackedProduct.MaxAmount), policy);

                    var app = LoanApplication.Submit(ref1, trackedCustomer, trackedProduct, rate, 2_000_000m, 48, "Car purchase", 300_000m, 0m, 0m, eligibility, trackedDocs, now);
                    apps.Add(app);
                    await uow.SaveChangesAsync();

                    Assert.True(app.RowVersion > 0u);
                    var initialXmin = app.RowVersion;

                    // Update via AssignOfficers and verify xmin advances on PostgreSQL.
                    var trackedOfficer1 = (await users.GetByIdAsync(officer1.Id))!;
                    var trackedOfficer2 = (await users.GetByIdAsync(officer2.Id))!;
                    var trackedAdmin = (await users.GetByIdAsync(admin.Id))!;
                    app.AssignOfficers(trackedOfficer1, trackedOfficer2, trackedAdmin, now.AddMinutes(5));
                    await uow.SaveChangesAsync();

                    Assert.True(app.RowVersion > initialXmin);
                }
                finally
                {
                    await tx.RollbackAsync();
                }
            });
        }
    }
}
