using System.Threading.Channels;

namespace WardlineAI.Maui.Services.Chat;

// The chat hub connection as ChatService needs it, with no SignalR types in
// sight. Two reasons: ChatService can then be linked into WardlineAI.Maui.Tests
// without dragging SignalR in, and HubConnection is sealed, so the connect and
// retry logic could not otherwise be tested at all.
//
// SignalRChatConnection is the only implementation that talks to SignalR.

public enum ChatConnectionState
{
    Disconnected,
    Connecting,
    Reconnecting,
    Connected,
}

public interface IChatConnection : IAsyncDisposable
{
    ChatConnectionState State { get; }

    Task StartAsync(CancellationToken cancellationToken = default);

    Task StopAsync(CancellationToken cancellationToken = default);

    Task<T> InvokeAsync<T>(string method, CancellationToken cancellationToken = default);

    Task InvokeAsync(string method, CancellationToken cancellationToken = default);

    Task<ChannelReader<T>> StreamAsChannelAsync<T>(
        string method, object argument, CancellationToken cancellationToken = default);
}

// A connection is built per attempt, not once per app: a connection that failed
// to start, or that automatic reconnect has given up on, is thrown away rather
// than reused (see ChatService.ConnectedAsync).
public interface IChatConnectionFactory
{
    IChatConnection Create();
}
