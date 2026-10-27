using Microsoft.AspNetCore.SignalR.Client;

namespace WardlineAI.Maui.Services.Chat;

public sealed class ChatService(ApiOptions apiOptions, SessionService session) : IAsyncDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private HubConnection? _connection;

    public async Task<IReadOnlyList<ChatMessage>> GetHistoryAsync(CancellationToken cancellationToken = default)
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

file sealed record ChatStreamChunk(string? TextDelta, bool IsFinal, bool CrisisFlag, bool IsError);
