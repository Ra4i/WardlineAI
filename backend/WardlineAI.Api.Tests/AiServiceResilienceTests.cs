using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Tests;

public class AiServiceResilienceTests
{
    private const string TestApiKey = "test-only-ai-service-api-key";

    private static readonly object Emotion = new { tag = "sad", confidence = 0.9 };

    private static readonly object RiskNotEnoughData = new { status = "not_enough_data", daysProvided = 3, minimumDays = 14 };

    // --- the key is sent -------------------------------------------------------

    [Fact]
    public async Task The_api_key_is_sent_with_an_emotion_request()
    {
        var handler = new ScriptedHandler().Then(Respond(HttpStatusCode.OK, Emotion));
        using var factory = new WardlineApiFactory(aiHandler: handler);

        var tag = await factory.Services.GetRequiredService<AiServiceClient>().ClassifyEmotionAsync("hi");

        Assert.Equal("sad", tag?.Tag);
        Assert.Equal(TestApiKey, Assert.Single(handler.Requests).ApiKey);
    }

    [Fact]
    public async Task The_api_key_is_sent_with_a_risk_request()
    {
        var handler = new ScriptedHandler().Then(Respond(HttpStatusCode.OK, RiskNotEnoughData));
        using var factory = new WardlineApiFactory(aiHandler: handler);

        var result = await factory.Services.GetRequiredService<AiServiceClient>().PredictRiskAsync([], [], []);

        Assert.NotNull(result);
        Assert.Equal(TestApiKey, Assert.Single(handler.Requests).ApiKey);
    }

    [Fact]
    public async Task The_api_key_is_sent_again_on_the_retry()
    {
        var handler = new ScriptedHandler()
            .Then(Respond(HttpStatusCode.ServiceUnavailable))
            .Then(Respond(HttpStatusCode.OK, Emotion));
        using var factory = new WardlineApiFactory(aiHandler: handler);

        await factory.Services.GetRequiredService<AiServiceClient>().ClassifyEmotionAsync("hi");

        Assert.Equal(2, handler.Requests.Count);
        Assert.All(handler.Requests, request => Assert.Equal(TestApiKey, request.ApiKey));
    }

    // --- one retry --------------------------------------------------------------

    [Fact]
    public async Task A_503_is_retried_once_and_the_second_answer_is_used()
    {
        var handler = new ScriptedHandler()
            .Then(Respond(HttpStatusCode.ServiceUnavailable))
            .Then(Respond(HttpStatusCode.OK, Emotion));

        var tag = await CreateClient(handler).ClassifyEmotionAsync("hi");

        Assert.Equal("sad", tag?.Tag);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task A_risk_prediction_is_retried_once_on_a_500()
    {
        var handler = new ScriptedHandler()
            .Then(Respond(HttpStatusCode.InternalServerError))
            .Then(Respond(HttpStatusCode.OK, RiskNotEnoughData));

        var result = await CreateClient(handler).PredictRiskAsync([], [], []);

        Assert.NotNull(result);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task A_transport_failure_is_retried_once()
    {
        var handler = new ScriptedHandler()
            .Then(Fail(new HttpRequestException("Connection refused.")))
            .Then(Respond(HttpStatusCode.OK, Emotion));

        var tag = await CreateClient(handler).ClassifyEmotionAsync("hi");

        Assert.Equal("sad", tag?.Tag);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task A_timeout_is_retried_once()
    {
        var handler = new ScriptedHandler()
            .Then(HangUntilCancelled)
            .Then(Respond(HttpStatusCode.OK, Emotion));

        var tag = await CreateClient(handler, timeout: TimeSpan.FromMilliseconds(150)).ClassifyEmotionAsync("hi");

        Assert.Equal("sad", tag?.Tag);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    public async Task A_4xx_is_never_retried(HttpStatusCode status)
    {
        var handler = new ScriptedHandler()
            .Then(Respond(status))
            .Then(Respond(HttpStatusCode.OK, Emotion));

        var tag = await CreateClient(handler).ClassifyEmotionAsync("hi");

        Assert.Null(tag);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task A_400_on_a_risk_prediction_is_never_retried()
    {
        var handler = new ScriptedHandler()
            .Then(Respond(HttpStatusCode.BadRequest))
            .Then(Respond(HttpStatusCode.OK, RiskNotEnoughData));

        var result = await CreateClient(handler).PredictRiskAsync([], [], []);

        Assert.Null(result);
        Assert.Single(handler.Requests);
    }

    // --- the fallback still applies ----------------------------------------------

    [Fact]
    public async Task Two_failures_in_a_row_leave_the_emotion_unknown_so_chat_falls_back()
    {
        var handler = new ScriptedHandler()
            .Then(Respond(HttpStatusCode.ServiceUnavailable))
            .Then(Respond(HttpStatusCode.ServiceUnavailable))
            .Then(Respond(HttpStatusCode.OK, Emotion));

        var tag = await CreateClient(handler).ClassifyEmotionAsync("hi");

        Assert.Null(tag);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task Two_failures_in_a_row_leave_the_stored_forecast_standing()
    {
        var handler = new ScriptedHandler()
            .Then(Respond(HttpStatusCode.BadGateway))
            .Then(Fail(new HttpRequestException("Connection refused.")));

        var result = await CreateClient(handler).PredictRiskAsync([], [], []);

        Assert.Null(result);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task The_timeout_is_honoured_on_both_attempts_and_then_the_call_gives_up()
    {
        var handler = new ScriptedHandler().Then(HangUntilCancelled).Then(HangUntilCancelled);
        var stopwatch = Stopwatch.StartNew();

        var tag = await CreateClient(handler, timeout: TimeSpan.FromMilliseconds(200)).ClassifyEmotionAsync("hi");

        Assert.Null(tag);
        Assert.Equal(2, handler.Requests.Count);
        Assert.InRange(stopwatch.Elapsed, TimeSpan.FromMilliseconds(350), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task The_retry_waits_for_the_configured_delay()
    {
        var handler = new ScriptedHandler()
            .Then(Respond(HttpStatusCode.ServiceUnavailable))
            .Then(Respond(HttpStatusCode.OK, Emotion));
        var stopwatch = Stopwatch.StartNew();

        await CreateClient(handler, retryDelayMilliseconds: 300).ClassifyEmotionAsync("hi");

        Assert.True(stopwatch.Elapsed >= TimeSpan.FromMilliseconds(250), stopwatch.Elapsed.ToString());
    }

    [Fact]
    public async Task A_caller_that_cancels_is_not_retried()
    {
        var handler = new ScriptedHandler().Then(HangUntilCancelled).Then(Respond(HttpStatusCode.OK, Emotion));
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateClient(handler).ClassifyEmotionAsync("hi", cancellation.Token));

        Assert.Single(handler.Requests);
    }

    // --- the key is never logged -------------------------------------------------

    [Fact]
    public async Task The_api_key_never_appears_in_a_log_message()
    {
        var handler = new ScriptedHandler()
            .Then(Respond(HttpStatusCode.ServiceUnavailable))
            .Then(Fail(new HttpRequestException("Connection refused.")));
        var logger = new CapturingLogger();
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://ai-service.invalid") };
        http.DefaultRequestHeaders.Add(AiServiceClient.ApiKeyHeader, TestApiKey);
        var client = new AiServiceClient(http, logger, Options.Create(new AiServiceOptions { RetryDelayMilliseconds = 0 }));

        await client.ClassifyEmotionAsync("hi");

        Assert.NotEmpty(logger.Entries);
        Assert.DoesNotContain(logger.Entries, entry => entry.Contains(TestApiKey, StringComparison.Ordinal));
    }

    // --- options ----------------------------------------------------------------

    [Fact]
    public void The_defaults_are_a_ten_second_timeout_and_a_short_retry_delay()
    {
        var options = new AiServiceOptions();

        Assert.Equal(10, options.TimeoutSeconds);
        Assert.InRange(options.RetryDelayMilliseconds, 100, 2000);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("CHANGE_ME")]
    [InlineData("0123456789abcde")]
    public void A_missing_or_short_api_key_is_refused_with_how_to_generate_one(string key)
    {
        var error = ValidationErrorFor(key);

        Assert.NotNull(error);
        Assert.Contains("AiService:ApiKey", error, StringComparison.Ordinal);
        Assert.Contains("openssl rand -hex 32", error, StringComparison.Ordinal);
    }

    [Fact]
    public void A_sixteen_character_api_key_is_accepted()
    {
        Assert.Null(ValidationErrorFor("0123456789abcdef"));
    }

    [Fact]
    public void The_api_never_starts_without_an_ai_service_api_key()
    {
        using var factory = new WardlineApiFactory(configurationOverrides: new Dictionary<string, string?>
        {
            ["AiService:ApiKey"] = "",
        });

        var exception = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains("AiService:ApiKey", exception.ToString(), StringComparison.Ordinal);
    }

    // --- helpers ----------------------------------------------------------------

    private static string? ValidationErrorFor(string key)
    {
        using var provider = new ServiceCollection()
            .AddOptions<AiServiceOptions>()
            .Configure(options =>
            {
                options.BaseUrl = "http://ai-service.invalid";
                options.ApiKey = key;
            })
            .ValidateDataAnnotations()
            .Services
            .BuildServiceProvider();

        try
        {
            _ = provider.GetRequiredService<IOptions<AiServiceOptions>>().Value;

            return null;
        }
        catch (OptionsValidationException exception)
        {
            return exception.Message;
        }
    }

    private static AiServiceClient CreateClient(
        ScriptedHandler handler, TimeSpan? timeout = null, int retryDelayMilliseconds = 0) =>
        new(
            new HttpClient(handler)
            {
                BaseAddress = new Uri("http://ai-service.invalid"),
                Timeout = timeout ?? TimeSpan.FromSeconds(30),
            },
            new CapturingLogger(),
            Options.Create(new AiServiceOptions { RetryDelayMilliseconds = retryDelayMilliseconds }));

    private static Step Respond(HttpStatusCode status, object? body = null) =>
        (_, _) => Task.FromResult(new HttpResponseMessage(status)
        {
            Content = body is null ? null : JsonContent.Create(body),
        });

    private static Step Fail(Exception exception) => (_, _) => throw exception;

    private static async Task<HttpResponseMessage> HangUntilCancelled(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.Infinite, cancellationToken);

        throw new InvalidOperationException("unreachable");
    }

    private delegate Task<HttpResponseMessage> Step(HttpRequestMessage request, CancellationToken cancellationToken);

    private sealed record ObservedRequest(string Path, string? ApiKey);

    // Answers each request with the next scripted step, in order.
    private sealed class ScriptedHandler : HttpMessageHandler
    {
        private readonly Queue<Step> _steps = new();

        public List<ObservedRequest> Requests { get; } = [];

        public ScriptedHandler Then(Step step)
        {
            _steps.Enqueue(step);

            return this;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(new ObservedRequest(
                request.RequestUri!.AbsolutePath,
                request.Headers.TryGetValues(AiServiceClient.ApiKeyHeader, out var values) ? values.Single() : null));

            return _steps.Dequeue()(request, cancellationToken);
        }
    }

    private sealed class CapturingLogger : ILogger<AiServiceClient>
    {
        public List<string> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add(formatter(state, exception) + exception);
    }
}
