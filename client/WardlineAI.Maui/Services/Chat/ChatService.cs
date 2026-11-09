using System.Diagnostics;
using System.Threading.Channels;

namespace WardlineAI.Maui.Services.Chat;

public sealed class ChatService : IAsyncDisposable
{
    // How long a connection already on its way is given to settle before it is
    // thrown away and a fresh one is built. Long enough for a slow phone
    // handshake, short enough that a retry tap does not feel stuck.
    public static readonly TimeSpan SettleTimeout = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan SettlePollInterval = TimeSpan.FromMilliseconds(100);

    private readonly IChatConnectionFactory _factory;
    private readonly TimeSpan _settleTimeout;

    // Serializes the whole connect path, so two quick taps cannot build two
    // connections. The fast path above it only returns an already-connected one.
    private readonly SemaphoreSlim _gate = new(1, 1);

    private IChatConnection? _connection;

    public ChatService(IChatConnectionFactory factory)
        : this(factory, SettleTimeout)
    {
    }

    // The timeout is a parameter only so the tests do not have to wait ten
    // seconds for the rebuild path.
    internal ChatService(IChatConnectionFactory factory, TimeSpan settleTimeout)
    {
        _factory = factory;
        _settleTimeout = settleTimeout;
    }

    public async Task<IReadOnlyList<ChatMessage>> GetHistoryAsync(
        CancellationToken cancellationToken = default)
    {
        var connection = await ConnectedAsync(cancellationToken);

        return await connection.InvokeAsync<List<ChatMessage>>("GetHistory", cancellationToken);
    }

    // Only on the user's request: the server ends this persona's conversation
    // and the next message starts a new one. Opening the chat otherwise resumes.
    public async Task StartNewConversationAsync(CancellationToken cancellationToken = default)
    {
        var connection = await ConnectedAsync(cancellationToken);

        await connection.InvokeAsync("StartNewConversation", cancellationToken);
    }

    public async Task<ChatTurn> SendMessageAsync(
        string text, Action<string> onDelta, CancellationToken cancellationToken = default)
    {
        try
        {
            var connection = await ConnectedAsync(cancellationToken);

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
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogFailure("sending a message", exception);

            return ChatTurn.Error();
        }
    }

    // Returns a connection that is Connected, or throws trying.
    //
    // It used to hand back the cached connection whenever its state was not
    // Disconnected, which meant that a connection stuck in Connecting — or one
    // automatic reconnect had taken over — was returned without being started.
    // The caller's InvokeAsync then threw "the connection is not active"
    // locally, so nothing was sent, the server logged nothing, and every retry
    // tap failed the same instant way. A retry has to make a real attempt.
    private async Task<IChatConnection> ConnectedAsync(CancellationToken cancellationToken)
    {
        if (_connection is { State: ChatConnectionState.Connected } connected)
        {
            return connected;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_connection is { State: ChatConnectionState.Connected } stillConnected)
            {
                return stillConnected;
            }

            // Already on its way: give it the chance to finish rather than
            // tearing down a handshake that was about to succeed.
            if (_connection is { } settling
                && settling.State is ChatConnectionState.Connecting or ChatConnectionState.Reconnecting)
            {
                if (await SettledAsync(settling, cancellationToken))
                {
                    return settling;
                }

                // Still not connected, so it is not going to be. Throw it away:
                // a connection automatic reconnect has hold of will never be
                // startable again by us.
                await DiscardAsync(settling);
                _connection = null;
            }

            var connection = _connection ?? _factory.Create();
            _connection = connection;

            // Always a real network attempt, whether this is the first open or
            // the tenth retry.
            await connection.StartAsync(cancellationToken);

            return connection;
        }
        finally
        {
            _gate.Release();
        }
    }

    // True once the connection reached Connected; false if it settled into
    // anything else, or is still mid-flight when the timeout runs out.
    private async Task<bool> SettledAsync(
        IChatConnection connection, CancellationToken cancellationToken)
    {
        var waited = Stopwatch.StartNew();

        while (connection.State is ChatConnectionState.Connecting or ChatConnectionState.Reconnecting)
        {
            if (waited.Elapsed >= _settleTimeout)
            {
                LogFailure(
                    "waiting for the chat connection",
                    new TimeoutException(
                        $"still {connection.State} after {_settleTimeout.TotalSeconds:F0}s; building a new connection"));

                return false;
            }

            await Task.Delay(SettlePollInterval, cancellationToken);
        }

        return connection.State == ChatConnectionState.Connected;
    }

    // Stopping first so the transport closes tidily; neither call may stop the
    // retry, which is the whole point of discarding it.
    private static async Task DiscardAsync(IChatConnection connection)
    {
        try
        {
            await connection.StopAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            LogFailure("stopping the stale chat connection", exception);
        }

        try
        {
            await connection.DisposeAsync();
        }
        catch (Exception exception)
        {
            LogFailure("disposing the stale chat connection", exception);
        }
    }

    // The type and the message only. Never the user's message, a token or a
    // reply: Debug.WriteLine goes to logcat. It is [Conditional("DEBUG")], so
    // Release builds do not even call it.
    private static void LogFailure(string what, Exception exception)
    {
        Debug.WriteLine($"[WardlineAI.Chat] {what} failed: {exception.GetType().FullName}: {exception.Message}");

        for (var inner = exception.InnerException; inner is not null; inner = inner.InnerException)
        {
            Debug.WriteLine($"[WardlineAI.Chat]   inner: {inner.GetType().FullName}: {inner.Message}");
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }

        _gate.Dispose();
    }
}

file sealed record ChatStreamChunk(string? TextDelta, bool IsFinal, bool CrisisFlag, bool IsError);
