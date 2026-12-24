using Krikbuzz.Api.Data;
using Npgsql;

namespace Krikbuzz.Api.Tests;

public sealed class PostgresConnectionStringNormalizerTests
{
    [Fact]
    public void NormalizePreservesNpgsqlConnectionStrings()
    {
        const string connectionString = "Host=localhost;Database=krikbuzz;Username=fan;Password=pw";

        Assert.Equal(connectionString, PostgresConnectionStringNormalizer.Normalize(connectionString));
    }

    [Fact]
    public void NormalizeConvertsPostgresUriAndRequiresTls()
    {
        var connectionString = PostgresConnectionStringNormalizer.Normalize(
            "postgresql://fan:p%40ss@db.example:5433/krikbuzz_live?sslmode=require");
        var parsed = new NpgsqlConnectionStringBuilder(connectionString);

        Assert.Equal("db.example", parsed.Host);
        Assert.Equal(5433, parsed.Port);
        Assert.Equal("fan", parsed.Username);
        Assert.Equal("p@ss", parsed.Password);
        Assert.Equal("krikbuzz_live", parsed.Database);
        Assert.Equal(SslMode.Require, parsed.SslMode);
    }

    [Fact]
    public void NormalizeRejectsPostgresUrisWithoutCredentialsOrDatabase()
    {
        Assert.Throws<InvalidOperationException>(
            () => PostgresConnectionStringNormalizer.Normalize("postgres://db.example"));
    }
}
