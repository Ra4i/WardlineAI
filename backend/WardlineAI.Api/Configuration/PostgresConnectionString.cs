using Npgsql;

namespace WardlineAI.Api.Configuration;

// Hosts such as Render hand out a URL (postgres://user:password@host:5432/db).
// Npgsql's documentation describes only the keyword form (Host=...;Port=...),
// so a URL is converted to it; anything else passes through untouched.
public static class PostgresConnectionString
{
    private static readonly string[] UrlSchemes = ["postgres://", "postgresql://"];

    public static string ToNpgsql(string connectionString)
    {
        if (!UrlSchemes.Any(scheme => connectionString.StartsWith(scheme, StringComparison.OrdinalIgnoreCase)))
        {
            return connectionString;
        }

        // The message never repeats the string: it holds the password.
        const string Unusable =
            "Database:ConnectionString is a postgres:// URL that could not be used. It needs "
            + "a host, and special characters in the user name or password must be percent-encoded.";

        if (!Uri.TryCreate(connectionString, UriKind.Absolute, out var url) || string.IsNullOrEmpty(url.Host))
        {
            throw new InvalidOperationException(Unusable);
        }

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = url.Host,
            Port = url.IsDefaultPort || url.Port < 0 ? 5432 : url.Port,
        };

        var database = Uri.UnescapeDataString(url.AbsolutePath.Trim('/'));

        if (database.Length > 0)
        {
            builder.Database = database;
        }

        if (url.UserInfo.Length > 0)
        {
            var separator = url.UserInfo.IndexOf(':');
            var user = separator < 0 ? url.UserInfo : url.UserInfo[..separator];

            builder.Username = Uri.UnescapeDataString(user);

            if (separator >= 0)
            {
                builder.Password = Uri.UnescapeDataString(url.UserInfo[(separator + 1)..]);
            }
        }

        // The one query parameter in common use, mapped to Npgsql's SSL Mode.
        // Others are ignored rather than guessed at.
        foreach (var pair in url.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);

            if (parts[0].Equals("sslmode", StringComparison.OrdinalIgnoreCase) && parts.Length == 2
                && SslModeFor(Uri.UnescapeDataString(parts[1])) is { } mode)
            {
                builder.SslMode = mode;
            }
        }

        return builder.ConnectionString;
    }

    private static SslMode? SslModeFor(string value) => value.ToLowerInvariant() switch
    {
        "disable" => SslMode.Disable,
        "allow" => SslMode.Allow,
        "prefer" => SslMode.Prefer,
        "require" => SslMode.Require,
        "verify-ca" => SslMode.VerifyCA,
        "verify-full" => SslMode.VerifyFull,
        _ => null,
    };
}
