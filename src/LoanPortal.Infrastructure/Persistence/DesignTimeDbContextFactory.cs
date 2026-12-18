using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace LoanPortal.Infrastructure.Persistence;

/// <summary>
/// Enables `dotnet ef` design-time commands (migrations, script generation, schema inspection)
/// using `.env` / `.env.local` (preferring `DATABASE_URL_UNPOOLED`) or `ConnectionStrings:DefaultConnection`.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var dotEnv = PostgresConnectionStringHelper.LoadDotEnv(Directory.GetCurrentDirectory());
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(dotEnv)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = PostgresConnectionStringHelper.ResolveConnectionString(config, preferUnpooled: true);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
            })
            .Options;

        return new AppDbContext(options);
    }
}
