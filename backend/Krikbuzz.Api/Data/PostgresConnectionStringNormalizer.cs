using Npgsql;

namespace Krikbuzz.Api.Data;

public static class PostgresConnectionStringNormalizer
{
    public static string Normalize(string connectionString)
    {
        var isPostgresUri =
            connectionString.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
            || connectionString.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase);
        if (!isPostgresUri)
        {
            return connectionString;
        }

        if (!Uri.TryCreate(connectionString, UriKind.Absolute, out var uri))
        {
            throw new InvalidOperationException("The PostgreSQL URI is invalid.");
        }

        var credentialsSeparator = uri.UserInfo.IndexOf(':');
        var database = Uri.UnescapeDataString(uri.AbsolutePath.Trim('/'));
        if (credentialsSeparator <= 0
            || credentialsSeparator == uri.UserInfo.Length - 1
            || string.IsNullOrWhiteSpace(database))
        {
            throw new InvalidOperationException(
                "The PostgreSQL URI must include a username, password, and database.");
        }

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort ? 5432 : uri.Port,
            Username = Uri.UnescapeDataString(uri.UserInfo[..credentialsSeparator]),
            Password = Uri.UnescapeDataString(uri.UserInfo[(credentialsSeparator + 1)..]),
            Database = database,
            SslMode = SslMode.Require
        };

        return builder.ConnectionString;
    }
}
