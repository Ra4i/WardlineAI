using Microsoft.AspNetCore.Hosting;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Tests;

// These run without a database. POST /session reaches the controller, which
// fails to connect and answers 500; the rate limiter counts the request all the
// same, and what the tests assert on is the limiter's 429 versus anything else.
public class DeploymentHardeningTests
{
    private const string ForwardedFor = "X-Forwarded-For";

    // --- POST /session has its own, stricter limit -------------------------------

    [Fact]
    public void The_session_limit_defaults_to_ten_a_minute()
    {
        var options = new RateLimitingOptions();

        Assert.Equal(10, options.SessionPermitLimit);
        Assert.Equal(60, options.SessionWindowSeconds);
    }

    [Fact]
    public async Task The_eleventh_session_in_a_window_is_throttled_in_the_standard_error_shape()
    {
        using var factory = CreateFactory(sessionPermitLimit: 10);
        var client = factory.CreateClient();

        for (var i = 1; i <= 10; i++)
        {
            var response = await client.PostAsync("/session", null);

            Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
        }

        var throttled = await client.PostAsync("/session", null);

        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);

        var error = (await throttled.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error");

        Assert.Equal("rate_limited", error.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(error.GetProperty("message").GetString()));
    }

    [Fact]
    public async Task The_session_limit_is_configurable()
    {
        using var factory = CreateFactory(sessionPermitLimit: 2);
        var client = factory.CreateClient();

        Assert.NotEqual(HttpStatusCode.TooManyRequests, (await client.PostAsync("/session", null)).StatusCode);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, (await client.PostAsync("/session", null)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsync("/session", null)).StatusCode);
    }

    [Fact]
    public async Task The_session_limit_does_not_touch_other_routes()
    {
        using var factory = CreateFactory(sessionPermitLimit: 1);
        var client = factory.CreateClient();

        await client.PostAsync("/session", null);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsync("/session", null)).StatusCode);

        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
        }
    }

    // --- forwarded headers -------------------------------------------------------

    [Fact]
    public async Task With_forwarded_headers_on_different_client_addresses_get_different_buckets()
    {
        using var factory = CreateFactory(sessionPermitLimit: 1, forwardedHeaders: true);
        var client = factory.CreateClient();

        Assert.NotEqual(HttpStatusCode.TooManyRequests, (await SessionFrom(client, "203.0.113.1")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await SessionFrom(client, "203.0.113.1")).StatusCode);

        Assert.NotEqual(HttpStatusCode.TooManyRequests, (await SessionFrom(client, "203.0.113.2")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await SessionFrom(client, "203.0.113.2")).StatusCode);
    }

    [Fact]
    public async Task With_forwarded_headers_off_the_header_is_ignored_and_everyone_shares_a_bucket()
    {
        using var factory = CreateFactory(sessionPermitLimit: 1, forwardedHeaders: false);
        var client = factory.CreateClient();

        Assert.NotEqual(HttpStatusCode.TooManyRequests, (await SessionFrom(client, "203.0.113.1")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await SessionFrom(client, "203.0.113.2")).StatusCode);
    }

    [Fact]
    public async Task Forwarded_headers_are_off_unless_asked_for()
    {
        using var factory = new WardlineApiFactory(configurationOverrides: new Dictionary<string, string?>
        {
            ["RateLimiting:SessionPermitLimit"] = "1",
        });
        var client = factory.CreateClient();

        await SessionFrom(client, "203.0.113.1");

        Assert.Equal(HttpStatusCode.TooManyRequests, (await SessionFrom(client, "203.0.113.2")).StatusCode);
    }

    // --- the request log never carries the query string --------------------------

    [Fact]
    public async Task The_request_log_does_not_contain_the_token_a_hub_url_carries()
    {
        const string token = "SECRET-HUB-TOKEN-0123456789";
        var logs = new CapturedLogs();

        using var factory = CreateFactory(sessionPermitLimit: 10)
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Logging:LogLevel:WardlineAI.Api.Middleware.RequestLoggingMiddleware"] = "Information",
                    }));

                builder.ConfigureLogging(logging => logging.AddProvider(logs));
            });

        await factory.CreateClient().GetAsync($"/hubs/chat?access_token={token}");

        var entries = logs.Snapshot();

        Assert.Contains(entries, entry => entry.Contains("/hubs/chat", StringComparison.Ordinal));
        Assert.DoesNotContain(entries, entry => entry.Contains(token, StringComparison.Ordinal));
        Assert.DoesNotContain(entries, entry => entry.Contains("access_token", StringComparison.Ordinal));
    }

    // --- helpers -----------------------------------------------------------------

    private static Task<HttpResponseMessage> SessionFrom(HttpClient client, string forwardedFor)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/session");
        request.Headers.Add(ForwardedFor, forwardedFor);

        return client.SendAsync(request);
    }

    private static WardlineApiFactory CreateFactory(int sessionPermitLimit, bool? forwardedHeaders = null)
    {
        var overrides = new Dictionary<string, string?>
        {
            ["RateLimiting:SessionPermitLimit"] = sessionPermitLimit.ToString(),
            ["RateLimiting:SessionWindowSeconds"] = "60",
        };

        if (forwardedHeaders is { } enabled)
        {
            overrides["ForwardedHeaders:Enabled"] = enabled ? "true" : "false";
        }

        return new WardlineApiFactory(configurationOverrides: overrides);
    }

    private sealed class CapturedLogs : ILoggerProvider
    {
        private readonly List<string> _entries = [];

        public List<string> Snapshot()
        {
            lock (_entries)
            {
                return [.. _entries];
            }
        }

        public ILogger CreateLogger(string categoryName) => new Capture(this, categoryName);

        public void Dispose()
        {
        }

        private sealed class Capture(CapturedLogs owner, string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

            public void Log<TState>(
                LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                lock (owner._entries)
                {
                    owner._entries.Add($"{category}: {formatter(state, exception)} {exception}");
                }
            }
        }
    }
}
