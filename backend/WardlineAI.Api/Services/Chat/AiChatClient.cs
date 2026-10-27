using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Chat;

// The AI service's two LLM routes: POST /chat (streamed as NDJSON) and POST
// /summarize. A typed HttpClient with no timeout of its own: a streamed reply
// legitimately runs longer than any single request, so the deadlines below
// (first token, then the gap between pieces) are enforced here instead.
//
// Never logs a message, a summary or a context: only reasons and status codes.
public sealed class AiChatClient(HttpClient httpClient, IOptions<ChatOptions> options, ILogger<AiChatClient> logger)
{
    // Streams one reply. Throws ChatReplyUnavailableException when nothing was
    // streamed (so the caller can still answer another way) and
    // ChatReplyInterruptedException when the reply broke off after it started.
    public async IAsyncEnumerable<string> StreamReplyAsync(
        ChatReplyRequest request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var settings = options.Value;

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(settings.FirstTokenTimeoutSeconds));

        using var response = await OpenAsync(request, deadline.Token, cancellationToken);
        using var reader = new StreamReader(await BodyAsync(response, deadline.Token, cancellationToken));

        var started = false;

        while (await NextDeltaAsync(reader, started, deadline.Token, cancellationToken) is { } delta)
        {
            started = true;
            deadline.CancelAfter(TimeSpan.FromSeconds(settings.StreamIdleTimeoutSeconds));

            yield return delta;
        }
    }

    // The new summary, or null when there is none to store: the caller keeps
    // the old one and tries again on a later turn.
    public async Task<string?> SummarizeAsync(
        string? previousSummary, IReadOnlyList<ChatTurnMessage> messages, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(options.Value.SummarizeTimeoutSeconds));

        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                "/summarize", new SummarizeRequest(previousSummary, messages), deadline.Token);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("The AI service refused to summarize with {StatusCode}.", (int)response.StatusCode);
                return null;
            }

            var result = await response.Content.ReadFromJsonAsync<SummarizeResult>(deadline.Token);

            if (string.IsNullOrWhiteSpace(result?.Summary))
            {
                logger.LogWarning("The AI service returned an empty summary.");
                return null;
            }

            return result.Summary.Trim();
        }
        catch (Exception exception) when (
            exception is HttpRequestException or JsonException or OperationCanceledException
            && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The AI service could not summarize ({Reason}).", exception.GetType().Name);
            return null;
        }
    }

    private async Task<HttpResponseMessage> OpenAsync(
        ChatReplyRequest request, CancellationToken deadline, CancellationToken caller)
    {
        HttpResponseMessage response;

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, "/chat")
            {
                Content = JsonContent.Create(request),
            };

            response = await httpClient.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, deadline);
        }
        catch (Exception exception) when (
            exception is HttpRequestException or OperationCanceledException && !caller.IsCancellationRequested)
        {
            throw new ChatReplyUnavailableException(
                exception is OperationCanceledException ? "no first token in time" : "unreachable");
        }

        if (!response.IsSuccessStatusCode)
        {
            var status = (int)response.StatusCode;
            response.Dispose();

            throw new ChatReplyUnavailableException($"refused with {status}");
        }

        return response;
    }

    private static async Task<Stream> BodyAsync(
        HttpResponseMessage response, CancellationToken deadline, CancellationToken caller)
    {
        try
        {
            return await response.Content.ReadAsStreamAsync(deadline);
        }
        catch (Exception exception) when (
            exception is HttpRequestException or IOException or OperationCanceledException
            && !caller.IsCancellationRequested)
        {
            throw new ChatReplyUnavailableException("no reply body");
        }
    }

    // The next piece of text, or null once the reply is complete.
    private static async Task<string?> NextDeltaAsync(
        StreamReader reader, bool started, CancellationToken deadline, CancellationToken caller)
    {
        while (true)
        {
            string? line;

            try
            {
                line = await reader.ReadLineAsync(deadline);
            }
            catch (Exception exception) when (
                exception is HttpRequestException or IOException or OperationCanceledException
                && !caller.IsCancellationRequested)
            {
                throw Failure(started, exception is OperationCanceledException ? "timed out" : "stream broke");
            }

            if (line is null)
            {
                throw Failure(started, "stream ended without a done marker");
            }

            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            ChatStreamLine? parsed;

            try
            {
                parsed = JsonSerializer.Deserialize<ChatStreamLine>(line);
            }
            catch (JsonException)
            {
                throw Failure(started, "malformed stream line");
            }

            if (parsed is null || parsed.Error is not null)
            {
                throw Failure(started, "the AI service reported a failure");
            }

            if (!string.IsNullOrEmpty(parsed.Delta))
            {
                return parsed.Delta;
            }

            if (parsed.Done)
            {
                return started ? null : throw Failure(started, "empty reply");
            }
        }
    }

    private static Exception Failure(bool started, string reason) =>
        started ? new ChatReplyInterruptedException(reason) : new ChatReplyUnavailableException(reason);
}
