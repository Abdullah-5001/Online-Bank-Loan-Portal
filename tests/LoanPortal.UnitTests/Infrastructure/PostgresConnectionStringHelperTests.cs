using LoanPortal.Domain.Entities;
using LoanPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace LoanPortal.UnitTests.Infrastructure;

public class PostgresConnectionStringHelperTests
{
    [Fact]
    public void NormalizeConnectionString_converts_neon_postgresql_uri_with_ssl_and_channel_binding()
    {
        var uri = "postgresql://neondb_owner:p%40ss%3Aword@ep-cool-sky-123456-pooler.us-east-2.aws.neon.tech/neondb?sslmode=require&channel_binding=require";

        var normalized = PostgresConnectionStringHelper.NormalizeConnectionString(uri);
        var builder = new NpgsqlConnectionStringBuilder(normalized);

        Assert.Equal("ep-cool-sky-123456-pooler.us-east-2.aws.neon.tech", builder.Host);
        Assert.Equal(5432, builder.Port);
        Assert.Equal("neondb", builder.Database);
        Assert.Equal("neondb_owner", builder.Username);
        Assert.Equal("p@ss:word", builder.Password);
        Assert.Equal(SslMode.Require, builder.SslMode);
        Assert.Equal(ChannelBinding.Require, builder.ChannelBinding);
    }

    [Fact]
    public void NormalizeConnectionString_defaults_ssl_require_for_neon_hosts_and_supports_custom_port()
    {
        var uri = "postgres://user:secret@ep-demo.eu-central-1.aws.neon.tech:5433/bankdb";

        var builder = new NpgsqlConnectionStringBuilder(PostgresConnectionStringHelper.NormalizeConnectionString(uri));

        Assert.Equal("ep-demo.eu-central-1.aws.neon.tech", builder.Host);
        Assert.Equal(5433, builder.Port);
        Assert.Equal("bankdb", builder.Database);
        Assert.Equal(SslMode.Require, builder.SslMode);
    }

    [Fact]
    public void NormalizeConnectionString_preserves_standard_npgsql_key_value_strings()
    {
        var raw = "Host=localhost;Port=5432;Database=loan_portal;Username=postgres;Password=secret;SSL Mode=Prefer";

        var builder = new NpgsqlConnectionStringBuilder(PostgresConnectionStringHelper.NormalizeConnectionString(raw));

        Assert.Equal("localhost", builder.Host);
        Assert.Equal("loan_portal", builder.Database);
        Assert.Equal(SslMode.Prefer, builder.SslMode);
    }

    [Fact]
    public void ResolveConnectionString_prefers_default_connection_then_database_url_and_supports_unpooled()
    {
        var withBoth = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=primary;Database=db1;Username=u1",
                ["DATABASE_URL"] = "postgresql://u2:p2@ep-pooler.aws.neon.tech/db2?sslmode=require",
                ["DATABASE_URL_UNPOOLED"] = "postgresql://u3:p3@ep-direct.aws.neon.tech/db3?sslmode=require"
            })
            .Build();

        Assert.Equal("primary", new NpgsqlConnectionStringBuilder(PostgresConnectionStringHelper.ResolveConnectionString(withBoth)).Host);

        var envOnly = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "",
                ["DATABASE_URL"] = "postgresql://u2:p2@ep-pooler.aws.neon.tech/db2?sslmode=require",
                ["DATABASE_URL_UNPOOLED"] = "postgresql://u3:p3@ep-direct.aws.neon.tech/db3?sslmode=require"
            })
            .Build();

        Assert.Equal("ep-pooler.aws.neon.tech", new NpgsqlConnectionStringBuilder(PostgresConnectionStringHelper.ResolveConnectionString(envOnly)).Host);
        Assert.Equal("ep-direct.aws.neon.tech", new NpgsqlConnectionStringBuilder(PostgresConnectionStringHelper.ResolveConnectionString(envOnly, preferUnpooled: true)).Host);
    }

    [Fact]
    public void ResolveConnectionString_throws_when_unconfigured()
    {
        var empty = new ConfigurationBuilder().Build();
        Assert.Throws<InvalidOperationException>(() => PostgresConnectionStringHelper.ResolveConnectionString(empty));
    }

    [Fact]
    public void ParseDotEnvLines_ignores_comments_and_handles_quotes_and_equals_in_values()
    {
        var lines = new[]
        {
            "# Neon config",
            "",
            "DATABASE_URL='postgresql://user:pass@host/db?sslmode=require&channel_binding=require'",
            "export NEON_BRANCH=\"production\"",
            "NEON_BRANCH_ID=br-123"
        };

        var parsed = PostgresConnectionStringHelper.ParseDotEnvLines(lines)
            .ToDictionary(kv => kv.Key, kv => kv.Value);

        Assert.Equal("postgresql://user:pass@host/db?sslmode=require&channel_binding=require", parsed["DATABASE_URL"]);
        Assert.Equal("production", parsed["NEON_BRANCH"]);
        Assert.Equal("br-123", parsed["NEON_BRANCH_ID"]);
    }

    [Fact]
    public void AppDbContext_uses_npgsql_provider_and_postgres_compatible_constraints()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=model_check;Username=postgres")
            .Options;

        using var db = new AppDbContext(options);

        Assert.True(db.Database.IsNpgsql());

        var sequence = db.Model.FindSequence(AppDbContext.ReferenceSequence);
        Assert.NotNull(sequence);
        Assert.Equal(100001L, sequence.StartValue);
        Assert.Equal(1, sequence.IncrementBy);

        var entityTables = db.Model.GetEntityTypes().Select(t => t.GetTableName()).ToHashSet();
        Assert.Contains("Users", entityTables);
        Assert.Contains("RefreshTokens", entityTables);
        Assert.Contains("KiborRates", entityTables);
        Assert.Contains("LoanProducts", entityTables);
        Assert.Contains("LoanApplications", entityTables);
        Assert.Contains("OfficerAssignments", entityTables);
        Assert.Contains("Documents", entityTables);
        Assert.Contains("PaymentLogs", entityTables);
        Assert.Contains("ApplicationEvents", entityTables);

        var designModel = db.GetService<IDesignTimeModel>().Model;
        foreach (var entity in designModel.GetEntityTypes())
        {
            foreach (var constraint in entity.GetCheckConstraints())
            {
                Assert.DoesNotContain("[", constraint.Sql);
                Assert.DoesNotContain("]", constraint.Sql);
            }
        }

        var rowVersion = db.Model.FindEntityType(typeof(LoanApplication))!.FindProperty(nameof(LoanApplication.RowVersion))!;
        Assert.True(rowVersion.IsConcurrencyToken);
        Assert.Equal("xmin", rowVersion.GetColumnName());
    }
}
