using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Memory;
using Npgsql;

namespace LoanPortal.Infrastructure.Persistence;

/// <summary>
/// Resolves PostgreSQL / Neon connection strings from ASP.NET Core configuration or `.env` / `.env.local`
/// and normalizes libpq-style `postgresql://` URIs into Npgsql connection strings.
/// </summary>
public static class PostgresConnectionStringHelper
{
    public static string ResolveConnectionString(IConfiguration configuration, bool preferUnpooled = false)
    {
        var configured = configuration.GetConnectionString("DefaultConnection");
        var raw = !string.IsNullOrWhiteSpace(configured)
            ? configured
            : preferUnpooled
                ? FirstNonEmpty(configuration["DATABASE_URL_UNPOOLED"], configuration["DATABASE_URL"])
                : FirstNonEmpty(configuration["DATABASE_URL"], configuration["DATABASE_URL_UNPOOLED"]);

        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new InvalidOperationException(
                "PostgreSQL connection string is not configured. Set ConnectionStrings:DefaultConnection or DATABASE_URL (for example in .env.local via `neon init`).");
        }

        return NormalizeConnectionString(raw);
    }

    public static string NormalizeConnectionString(string rawConnectionString)
    {
        if (string.IsNullOrWhiteSpace(rawConnectionString))
            throw new ArgumentException("Connection string cannot be empty.", nameof(rawConnectionString));

        var trimmed = rawConnectionString.Trim();
        if (!trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return new NpgsqlConnectionStringBuilder(trimmed).ConnectionString;
        }

        var uri = new Uri(trimmed);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'))
        };

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            var colonIndex = uri.UserInfo.IndexOf(':');
            if (colonIndex >= 0)
            {
                builder.Username = Uri.UnescapeDataString(uri.UserInfo[..colonIndex]);
                builder.Password = Uri.UnescapeDataString(uri.UserInfo[(colonIndex + 1)..]);
            }
            else
            {
                builder.Username = Uri.UnescapeDataString(uri.UserInfo);
            }
        }

        var hasSslMode = false;
        if (!string.IsNullOrEmpty(uri.Query))
        {
            foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var eq = pair.IndexOf('=');
                var key = Uri.UnescapeDataString(eq >= 0 ? pair[..eq] : pair).ToLowerInvariant();
                var value = eq >= 0 ? Uri.UnescapeDataString(pair[(eq + 1)..]) : string.Empty;

                switch (key)
                {
                    case "sslmode":
                        hasSslMode = true;
                        builder.SslMode = ParseSslMode(value);
                        break;
                    case "channel_binding":
                        builder.ChannelBinding = ParseChannelBinding(value);
                        break;
                    case "application_name":
                        builder.ApplicationName = value;
                        break;
                    case "connect_timeout":
                        if (int.TryParse(value, out var timeout)) builder.Timeout = timeout;
                        break;
                    case "pooling":
                        if (bool.TryParse(value, out var pooling)) builder.Pooling = pooling;
                        break;
                    case "options":
                        builder.Options = value;
                        break;
                    case "uselibpqcompat":
                        // libpq-specific query hint from Neon connection strings; Npgsql handles sslmode directly.
                        break;
                }
            }
        }

        if (!hasSslMode && builder.Host.EndsWith(".neon.tech", StringComparison.OrdinalIgnoreCase))
            builder.SslMode = SslMode.Require;

        return builder.ConnectionString;
    }

    public static IConfigurationBuilder AddNeonDotEnv(this IConfigurationBuilder builder, string? startDirectory = null)
    {
        var values = LoadDotEnv(startDirectory);
        if (values.Count == 0) return builder;

        var source = new MemoryConfigurationSource { InitialData = values };
        // Insert after JSON config files but before user secrets / environment variables so secrets & env vars take precedence.
        var insertIndex = 0;
        for (var i = 0; i < builder.Sources.Count; i++)
        {
            var typeName = builder.Sources[i].GetType().Name;
            if (typeName.Contains("Json", StringComparison.Ordinal))
                insertIndex = i + 1;
        }
        builder.Sources.Insert(insertIndex, source);
        return builder;
    }

    public static IReadOnlyDictionary<string, string?> LoadDotEnv(string? startDirectory = null)
    {
        var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var root = FindEnvDirectory(startDirectory ?? Directory.GetCurrentDirectory())
            ?? FindEnvDirectory(AppContext.BaseDirectory);

        if (root is null) return result;

        foreach (var fileName in new[] { ".env", ".env.local" })
        {
            var path = Path.Combine(root, fileName);
            if (!File.Exists(path)) continue;

            foreach (var entry in ParseDotEnvLines(File.ReadAllLines(path)))
                result[entry.Key] = entry.Value;
        }

        return result;
    }

    public static IEnumerable<KeyValuePair<string, string?>> ParseDotEnvLines(IEnumerable<string> lines)
    {
        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;

            if (line.StartsWith("export ", StringComparison.Ordinal))
                line = line["export ".Length..].TrimStart();

            var eq = line.IndexOf('=');
            if (eq <= 0) continue;

            var key = line[..eq].Trim();
            var value = line[(eq + 1)..].Trim();

            if (value.Length >= 2 &&
                ((value.StartsWith('"') && value.EndsWith('"')) ||
                 (value.StartsWith('\'') && value.EndsWith('\''))))
            {
                value = value[1..^1];
            }

            if (key.Length > 0)
                yield return new KeyValuePair<string, string?>(key, value);
        }
    }

    private static string? FindEnvDirectory(string startPath)
    {
        if (string.IsNullOrWhiteSpace(startPath)) return null;
        var dir = new DirectoryInfo(startPath);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, ".env.local")) ||
                File.Exists(Path.Combine(dir.FullName, ".env")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        return null;
    }

    private static string? FirstNonEmpty(params string?[] candidates) =>
        candidates.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c));

    private static SslMode ParseSslMode(string value) => value.Trim().ToLowerInvariant() switch
    {
        "disable" => SslMode.Disable,
        "allow" => SslMode.Allow,
        "prefer" => SslMode.Prefer,
        "require" => SslMode.Require,
        "verify-ca" => SslMode.VerifyCA,
        "verify-full" => SslMode.VerifyFull,
        _ => throw new ArgumentException($"Unsupported sslmode value '{value}'.", nameof(value))
    };

    private static ChannelBinding ParseChannelBinding(string value) => value.Trim().ToLowerInvariant() switch
    {
        "disable" => ChannelBinding.Disable,
        "prefer" => ChannelBinding.Prefer,
        "require" => ChannelBinding.Require,
        _ => throw new ArgumentException($"Unsupported channel_binding value '{value}'.", nameof(value))
    };
}
