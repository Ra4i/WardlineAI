using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace WardlineAI.Maui.Services.PeerChat;

public sealed record PeerChatMessage(long Id, string Pseudonym, string Text, DateTimeOffset CreatedAt, bool Mine);

public enum PeerChatFailure
{
    // 403: the stored mode is not parent.
    NotAParent,

    // 404: the server has the chat switched off.
    Unavailable,

    // 429.
    TooFast,

    // 400: the message itself was refused; the server's text explains why.
    Rejected,

    // Anything else, including no connection.
    Unreachable,
}

public sealed class PeerChatException(PeerChatFailure failure, string message) : Exception(message)
{
    public PeerChatFailure Failure { get; } = failure;
}

// The parents' room over REST. A refusal from the server becomes a
// PeerChatException whose message is already the Bulgarian text to show.
public sealed class PeerChatService(WardlineApiClient api)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // after: only messages newer than this id; null for the latest page.
    public async Task<IReadOnlyList<PeerChatMessage>> GetAsync(
        long? after = null, CancellationToken cancellationToken = default)
    {
        var url = after is { } id ? $"/peer-chat/messages?after={id}" : "/peer-chat/messages";

        using var response = await SendAsync(
            () => api.Http.GetAsync(url, cancellationToken), cancellationToken);

        await EnsureAsync(response, cancellationToken);

        return await response.Content.ReadFromJsonAsync<List<PeerChatMessage>>(Json, cancellationToken) ?? [];
    }

    public async Task<PeerChatMessage> SendMessageAsync(string text, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(
            () => api.Http.PostAsJsonAsync("/peer-chat/messages", new { text }, cancellationToken), cancellationToken);

        await EnsureAsync(response, cancellationToken);

        return await response.Content.ReadFromJsonAsync<PeerChatMessage>(Json, cancellationToken)
            ?? throw new PeerChatException(PeerChatFailure.Unreachable, PeerChatLabels.SendFailed);
    }

    public async Task ReportAsync(long messageId, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(
            () => api.Http.PostAsync($"/peer-chat/messages/{messageId}/report", null, cancellationToken),
            cancellationToken);

        await EnsureAsync(response, cancellationToken);
    }

    private static async Task<HttpResponseMessage> SendAsync(
        Func<Task<HttpResponseMessage>> send, CancellationToken cancellationToken)
    {
        try
        {
            return await send();
        }
        catch (HttpRequestException)
        {
            throw new PeerChatException(PeerChatFailure.Unreachable, PeerChatLabels.NoConnection);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // A timeout. The caller cancelling is not caught: it propagates as
            // its own cancellation, which is how the screen closing stops a poll.
            throw new PeerChatException(PeerChatFailure.Unreachable, PeerChatLabels.NoConnection);
        }
    }

    private static async Task EnsureAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        throw response.StatusCode switch
        {
            HttpStatusCode.Forbidden => new PeerChatException(PeerChatFailure.NotAParent, PeerChatLabels.NotAParent),
            HttpStatusCode.NotFound => new PeerChatException(PeerChatFailure.Unavailable, PeerChatLabels.Unavailable),
            HttpStatusCode.TooManyRequests => new PeerChatException(PeerChatFailure.TooFast, PeerChatLabels.TooFast),
            HttpStatusCode.BadRequest => new PeerChatException(
                PeerChatFailure.Rejected, await ReadMessageAsync(response, cancellationToken) ?? PeerChatLabels.SendFailed),
            _ => new PeerChatException(PeerChatFailure.Unreachable, PeerChatLabels.NoConnection),
        };
    }

    private static async Task<string?> ReadMessageAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var body = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);

            return body.GetProperty("error").GetProperty("message").GetString();
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }
}
