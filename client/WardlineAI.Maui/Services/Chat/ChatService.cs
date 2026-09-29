using Microsoft.AspNetCore.SignalR.Client;

namespace WardlineAI.Maui.Services.Chat;

// The 24/7 companion chat's connection to the hub.
//
// One connection, opened the first time any method is used and kept for the
// app's lifetime rather than one per call — a hub connection carries its own
// handshake and authentication, and reopening it for every turn would add a
// round trip nobody asked for.
public sealed class ChatService(ApiOptions apiOptions, SessionService session) : IAsyncDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private HubConnection? _connection;

    // Everything the caller's own conversation holds, oldest first — the
    // chat screen's load-on-open. Never starts a conversation on its own;
    // an account that has never chatted gets back an empty list. Unlike
    // SendMessageAsync below, a connection failure here is allowed to throw:
    // the caller needs to tell "never chatted yet" apart from "could not
    // reach the server at all" to show the right empty-state message.
    public async Task<IReadOnlyList<ChatMessage>> GetHistoryAsync(CancellationToken cancellationToken = default)
    {
        var connection = await ConnectedAsync(cancellationToken);

        return await connection.InvokeAsync<List<ChatMessage>>("GetHistory", cancellationToken);
    }

    // One turn: sends the person's own text and streams the reply back as it
    // arrives, invoking onDelta for each piece — the same word-by-word
    // effect the backend's dialogue engine produces server-side (see
    // ChatTurnOrchestrator), rather than a single round trip. There is no
    // guided-options turn any more: the companion chat is free text only,
    // answered by an in-house dialogue engine rather than a decision tree.
    //
    // A failure — the connection itself, or the hub reporting the turn could
    // not complete — resolves to a ChatTurn with IsError rather than a
    // thrown exception reaching the caller mid-render, so the screen can
    // show its own calm wording and the crisis-resources link in exactly the
    // same place a real reply would have appeared.
    public async Task<ChatTurn> SendMessageAsync(
        string text, Action<string> onDelta, CancellationToken cancellationToken = default)
    {
        try
        {
            var connection = await ConnectedAsync(cancellationToken);

            // Argument order matters here: StreamAsChannelAsync's overloads
            // are fixed-arity (arg1, arg2, ..., cancellationToken), always
            // with the token last. Passing it before `text` silently binds
            // to a different overload — the token becomes the hub argument
            // and `text` fills the *next* one, so SignalR tries to
            // JSON-serialize a CancellationToken as a method argument, which
            // throws on its unserializable WaitHandle.
            var channel = await connection.StreamAsChannelAsync<ChatStreamChunk>(
                "SendMessage", text, cancellationToken);

            var crisisFlag = false;
            var isError = false;

            await foreach (var chunk in channel.ReadAllAsync(cancellationToken))
            {
                if (chunk.TextDelta is { } delta)
                {
                    onDelta(delta);
                }

                if (chunk.IsFinal)
                {
                    crisisFlag = chunk.CrisisFlag;
                    isError = chunk.IsError;
                }
            }

            return new ChatTurn(crisisFlag, isError);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return ChatTurn.Error();
        }
    }

    private async Task<HubConnection> ConnectedAsync(CancellationToken cancellationToken)
    {
        if (_connection is { State: HubConnectionState.Connected } connected)
        {
            return connected;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_connection is { State: HubConnectionState.Connected } stillConnected)
            {
                return stillConnected;
            }

            _connection ??= new HubConnectionBuilder()
                .WithUrl(new Uri(apiOptions.BaseAddress, "/hubs/chat"), options =>
                {
                    // The same token every other request carries, just
                    // reached through the query string rather than a header
                    // — see the backend's OnMessageReceived, which exists
                    // because not every SignalR transport can set one.
                    options.AccessTokenProvider = async () => (string?)await session.GetTokenAsync();
                })
                .WithAutomaticReconnect()
                .Build();

            if (_connection.State == HubConnectionState.Disconnected)
            {
                await _connection.StartAsync(cancellationToken);
            }

            return _connection;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }
    }
}

// Mirrors the hub's ChatStreamChunk exactly — one piece of a streamed reply.
// TextDelta carries text to append on every chunk up to and including the
// crisis pointer the backend may add; it is null only on the final chunk.
// IsFinal marks the last chunk of a turn — CrisisFlag and IsError are only
// meaningful there, since neither is known until the turn is over.
file sealed record ChatStreamChunk(string? TextDelta, bool IsFinal, bool CrisisFlag, bool IsError);
