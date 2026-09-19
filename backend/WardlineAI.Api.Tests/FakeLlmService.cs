using System.Net;
using System.Text;
using System.Text.Json;

namespace WardlineAI.Api.Tests;

// Stands in for the LLM provider's Messages API (see LlmChatService) so a
// chat turn can be tested without a real model or network call.
//
// Responds with the same server-sent-event shape Anthropic's streaming API
// uses — one content_block_delta event per chunk, then message_stop — so
// LlmChatService's own SSE parsing runs for real in a test rather than being
// bypassed by a fake that hands back an already-assembled string.
public sealed class FakeLlmService : HttpMessageHandler
{
    private readonly Queue<string[]> _replies = new();
    private readonly Exception? _transportFailure;
    private readonly HttpStatusCode _failStatus;

    private FakeLlmService(Exception? transportFailure = null, HttpStatusCode failStatus = default)
    {
        _transportFailure = transportFailure;
        _failStatus = failStatus;
    }

    // The raw request bodies the backend sent, so a test can assert what was
    // actually forwarded (the system prompt, the message history) rather
    // than trusting that it was.
    public List<string> ObservedRequests { get; } = [];

    public int Calls => ObservedRequests.Count;

    // One successful reply, streamed as however many chunks the caller
    // hands in — a multi-chunk reply is what proves a turn is actually
    // streamed rather than returned in one piece.
    public static FakeLlmService Replying(params string[] chunks)
    {
        var fake = new FakeLlmService();
        fake._replies.Enqueue(chunks);
        return fake;
    }

    // Queues one more reply, for the next call after the ones already queued
    // — a multi-turn test exercises more than one call to the provider.
    public FakeLlmService ThenReplying(params string[] chunks)
    {
        _replies.Enqueue(chunks);
        return this;
    }

    public static FakeLlmService Unreachable() => new(new HttpRequestException("Connection refused."));

    public static FakeLlmService Failing(HttpStatusCode status = HttpStatusCode.InternalServerError) =>
        new(failStatus: status);

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null
            ? string.Empty
            : await request.Content.ReadAsStringAsync(cancellationToken);

        ObservedRequests.Add(body);

        if (_transportFailure is not null)
        {
            throw _transportFailure;
        }

        if (_failStatus != default)
        {
            return new HttpResponseMessage(_failStatus);
        }

        var chunks = _replies.Count > 0 ? _replies.Dequeue() : [];

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(BuildSse(chunks), Encoding.UTF8, "text/event-stream"),
        };
    }

    private static string BuildSse(IReadOnlyList<string> chunks)
    {
        var builder = new StringBuilder();

        foreach (var chunk in chunks)
        {
            var payload = JsonSerializer.Serialize(new
            {
                type = "content_block_delta",
                index = 0,
                delta = new { type = "text_delta", text = chunk },
            });

            builder.Append("event: content_block_delta\n");
            builder.Append("data: ").Append(payload).Append("\n\n");
        }

        builder.Append("event: message_stop\n");
        builder.Append("data: {\"type\":\"message_stop\"}\n\n");

        return builder.ToString();
    }
}
