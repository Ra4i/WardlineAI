using Npgsql;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Extensions;

namespace WardlineAI.Api.Tests;

public class PostgresConnectionStringTests
{
    private static NpgsqlConnectionStringBuilder Parse(string connectionString) =>
        new(PostgresConnectionString.ToNpgsql(connectionString));

    [Theory]
    [InlineData("postgres://user:secret@db.internal:5433/wardline")]
    [InlineData("postgresql://user:secret@db.internal:5433/wardline")]
    [InlineData("POSTGRES://user:secret@db.internal:5433/wardline")]
    public void A_url_becomes_the_same_connection_as_its_keyword_form(string url)
    {
        var parsed = Parse(url);

        Assert.Equal("db.internal", parsed.Host);
        Assert.Equal(5433, parsed.Port);
        Assert.Equal("wardline", parsed.Database);
        Assert.Equal("user", parsed.Username);
        Assert.Equal("secret", parsed.Password);
    }

    [Fact]
    public void A_url_without_a_port_uses_5432()
    {
        Assert.Equal(5432, Parse("postgres://u:p@dpg-abc-a/db").Port);
    }

    [Fact]
    public void Percent_encoded_characters_in_the_user_info_are_decoded()
    {
        var parsed = Parse("postgres://us%40er:p%3Bss%2Fw%3Drd%40x@host/db");

        Assert.Equal("us@er", parsed.Username);
        Assert.Equal("p;ss/w=rd@x", parsed.Password);
        Assert.Equal("host", parsed.Host);
    }

    [Fact]
    public void A_password_with_a_semicolon_survives_the_round_trip_as_one_value()
    {
        var converted = PostgresConnectionString.ToNpgsql("postgres://u:a%3Bb@host/db");

        Assert.Equal("a;b", new NpgsqlConnectionStringBuilder(converted).Password);
    }

    [Theory]
    [InlineData("require", SslMode.Require)]
    [InlineData("verify-full", SslMode.VerifyFull)]
    [InlineData("verify-ca", SslMode.VerifyCA)]
    [InlineData("disable", SslMode.Disable)]
    [InlineData("prefer", SslMode.Prefer)]
    public void The_sslmode_parameter_is_mapped(string value, SslMode expected)
    {
        Assert.Equal(expected, Parse($"postgres://u:p@host/db?sslmode={value}").SslMode);
    }

    [Fact]
    public void Without_sslmode_the_npgsql_default_stands()
    {
        Assert.Equal(new NpgsqlConnectionStringBuilder().SslMode, Parse("postgres://u:p@host/db").SslMode);
    }

    [Fact]
    public void An_unknown_query_parameter_is_ignored()
    {
        var parsed = Parse("postgres://u:p@host/db?application_name=x&sslmode=nonsense");

        Assert.Equal("db", parsed.Database);
        Assert.Equal(new NpgsqlConnectionStringBuilder().SslMode, parsed.SslMode);
    }

    [Theory]
    [InlineData("Host=localhost;Database=wardlineai;Username=postgres;Password=postgres")]
    [InlineData("Host=db;Port=5432;Database=x;Username=u;Password=p;SSL Mode=Require")]
    [InlineData("")]
    [InlineData("not a connection string")]
    public void A_keyword_style_string_passes_through_untouched(string connectionString)
    {
        Assert.Equal(connectionString, PostgresConnectionString.ToNpgsql(connectionString));
    }

    [Fact]
    public void A_keyword_string_that_merely_mentions_a_url_is_not_converted()
    {
        const string text = "Host=localhost;Application Name=postgres://x";

        Assert.Equal(text, PostgresConnectionString.ToNpgsql(text));
    }

    [Theory]
    [InlineData("postgres://")]
    [InlineData("postgres:///db")]
    public void An_unusable_url_is_refused_without_repeating_it(string url)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => PostgresConnectionString.ToNpgsql(url));

        Assert.Contains("Database:ConnectionString", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_refusal_never_contains_the_password()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => PostgresConnectionString.ToNpgsql("postgres://user:hunter2-secret@/db"));

        Assert.DoesNotContain("hunter2-secret", exception.Message, StringComparison.Ordinal);
    }
}

public class ListenPortTests
{
    [Theory]
    [InlineData("10000", "http://0.0.0.0:10000")]
    [InlineData("8080", "http://0.0.0.0:8080")]
    [InlineData("1", "http://0.0.0.0:1")]
    [InlineData("65535", "http://0.0.0.0:65535")]
    public void A_valid_port_becomes_a_listen_url(string port, string expected)
    {
        Assert.Equal(expected, ListenPort.UrlFor(port));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("65536")]
    [InlineData("80;rm")]
    public void Anything_else_leaves_the_configured_address_alone(string? port)
    {
        Assert.Null(ListenPort.UrlFor(port));
    }
}
