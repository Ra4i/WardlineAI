using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Tests;

public class HttpEmailSenderTests
{
    private const string ApiKey = "re_secret_key_value";
    private const string Address = "contact@example.com";

    [Fact]
    public async Task A_200_answer_is_a_delivery_and_the_request_matches_the_providers_contract()
    {
        var handler = ScriptedEmailHandler.Always(HttpStatusCode.OK);

        var sent = await CreateSender(handler).SendAsync(Address, "Subject line", "Body text");

        Assert.Equal(EmailSendResult.Delivered, sent);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://api.resend.com/emails", request.Uri.ToString());

        using var json = JsonDocument.Parse(request.Body);
        var root = json.RootElement;

        Assert.Equal(["from", "subject", "text", "to"], root.EnumerateObject().Select(p => p.Name).Order());
        Assert.Equal("onboarding@resend.dev", root.GetProperty("from").GetString());
        Assert.Equal([Address], root.GetProperty("to").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("Subject line", root.GetProperty("subject").GetString());
        Assert.Equal("Body text", root.GetProperty("text").GetString());
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, EmailSendResult.Permanent)]
    [InlineData(HttpStatusCode.Forbidden, EmailSendResult.Permanent)]
    [InlineData(HttpStatusCode.UnprocessableEntity, EmailSendResult.Permanent)]
    [InlineData(HttpStatusCode.TooManyRequests, EmailSendResult.Permanent)]
    [InlineData(HttpStatusCode.Accepted, EmailSendResult.Permanent)]
    [InlineData(HttpStatusCode.RequestTimeout, EmailSendResult.Retryable)]
    [InlineData(HttpStatusCode.InternalServerError, EmailSendResult.Retryable)]
    [InlineData(HttpStatusCode.BadGateway, EmailSendResult.Retryable)]
    [InlineData(HttpStatusCode.ServiceUnavailable, EmailSendResult.Retryable)]
    public async Task Any_answer_other_than_200_is_not_a_delivery_and_is_classified_without_throwing(
        HttpStatusCode status, EmailSendResult expected)
    {
        var sent = await CreateSender(ScriptedEmailHandler.Always(status)).SendAsync(Address, "s", "b");

        Assert.Equal(expected, sent);
    }

    [Fact]
    public async Task A_timeout_is_retryable_and_does_not_throw()
    {
        var sent = await CreateSender(new ScriptedEmailHandler().ThenTimesOut()).SendAsync(Address, "s", "b");

        Assert.Equal(EmailSendResult.Retryable, sent);
    }

    [Fact]
    public async Task A_connection_failure_is_retryable_and_does_not_throw()
    {
        var sent = await CreateSender(new ScriptedEmailHandler().ThenCannotConnect()).SendAsync(Address, "s", "b");

        Assert.Equal(EmailSendResult.Retryable, sent);
    }

    [Fact]
    public async Task A_caller_cancellation_is_not_swallowed()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CreateSender(new ScriptedEmailHandler().ThenTimesOut()).SendAsync(Address, "s", "b", cancelled.Token));
    }

    [Fact]
    public async Task Neither_the_key_nor_the_address_reaches_the_log()
    {
        var logger = new CapturingLogger();

        foreach (var handler in new[]
                 {
                     ScriptedEmailHandler.Always(HttpStatusCode.Unauthorized),
                     new ScriptedEmailHandler().ThenTimesOut(),
                     new ScriptedEmailHandler().ThenCannotConnect(),
                 })
        {
            await CreateSender(handler, logger).SendAsync(Address, "s", "b");
        }

        Assert.NotEmpty(logger.Entries);
        Assert.All(logger.Entries, entry =>
        {
            Assert.DoesNotContain(ApiKey, entry);
            Assert.DoesNotContain("example.com", entry);
        });
    }

    [Fact]
    public void A_missing_key_is_a_valid_configuration_that_means_no_provider()
    {
        Assert.False(new EmailOptions().IsConfigured);
        Assert.False(new EmailOptions { ApiKey = "  " }.IsConfigured);
        Assert.True(new EmailOptions { ApiKey = ApiKey }.IsConfigured);
    }

    private static HttpEmailSender CreateSender(HttpMessageHandler handler, CapturingLogger? logger = null) =>
        new(
            new HttpClient(handler),
            Options.Create(new EmailOptions { ApiKey = ApiKey }),
            (ILogger<HttpEmailSender>?)logger ?? NullLogger<HttpEmailSender>.Instance);

    private sealed class CapturingLogger : ILogger<HttpEmailSender>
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
