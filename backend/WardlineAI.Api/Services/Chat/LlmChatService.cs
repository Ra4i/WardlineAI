using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Entities.Chat;

namespace WardlineAI.Api.Services.Chat;

// Talks directly to the LLM provider's Messages API for the companion chat
// (TASK-018/020) — no longer relayed through ai-service's retired POST
// /chat. Registered as a typed HttpClient (see
// ServiceCollectionExtensions.AddLlmChatClient) whose base address, timeout
// and auth headers all come from LlmChatOptions; this class knows only the
// wire shape of one Messages API call.
//
// Never logs LlmChatOptions.ApiKey, and never will: it is set once, on the
// HttpClient's own default request headers, at registration — this class
// never reads it back out to put in a log line or an exception message.
public sealed class LlmChatService(HttpClient httpClient, IOptions<LlmChatOptions> options)
{
    // Streams the assistant's reply for one turn, one piece of text at a
    // time, as the provider's own response arrives. Throws on any failure —
    // a bad status code, a malformed stream, an unreachable host — because
    // what a failed turn means for persistence, and for someone who may be
    // in crisis, is ChatTurnOrchestrator's decision, not this class's.
    public async IAsyncEnumerable<string> StreamReplyAsync(
        string systemPrompt,
        IReadOnlyList<Message> history,
        string userText,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var settings = options.Value;

        var messages = history
            .Select(message => new LlmMessage(message.Role, message.Content))
            .Append(new LlmMessage(MessageRoles.User, userText))
            .ToList();

        var body = new LlmMessagesRequest(settings.Model, settings.MaxTokens, systemPrompt, messages);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/messages")
        {
            Content = JsonContent.Create(body),
        };

        using var response = await httpClient.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        response.EnsureSuccessStatusCode();

        var stream = await response.Content.ReadAsStreamAsync(cancellationToken);

        await using (stream)
        {
            using var reader = new StreamReader(stream);

            while (await reader.ReadLineAsync(cancellationToken) is { } line)
            {
                if (!line.StartsWith("data:", StringComparison.Ordinal))
                {
                    continue;
                }

                var payload = line["data:".Length..].Trim();

                if (payload.Length == 0)
                {
                    continue;
                }

                var text = TextDeltaFrom(payload);

                if (text is not null)
                {
                    yield return text;
                }
            }
        }
    }

    // The one shape this reads out of every server-sent event: a
    // content_block_delta carrying a slice of text. Every other event type
    // (message_start, content_block_start/stop, message_delta/stop, pings)
    // is silently skipped — this is a chat reply, not a transcript of the
    // provider's own protocol.
    private static string? TextDeltaFrom(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        if (!root.TryGetProperty("type", out var type) || type.GetString() != "content_block_delta")
        {
            return null;
        }

        if (!root.TryGetProperty("delta", out var delta) || !delta.TryGetProperty("text", out var text))
        {
            return null;
        }

        return text.GetString();
    }

    private sealed record LlmMessage(
        [property: JsonPropertyName("role")] string Role,
        [property: JsonPropertyName("content")] string Content);

    private sealed record LlmMessagesRequest(
        [property: JsonPropertyName("model")] string Model,
        [property: JsonPropertyName("max_tokens")] int MaxTokens,
        [property: JsonPropertyName("system")] string System,
        [property: JsonPropertyName("messages")] IReadOnlyList<LlmMessage> Messages)
    {
        [JsonPropertyName("stream")]
        public bool Stream { get; } = true;
    }
}
