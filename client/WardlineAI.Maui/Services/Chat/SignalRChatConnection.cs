using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR.Client;

namespace WardlineAI.Maui.Services.Chat;

// The only place SignalR is touched. Everything above it works against
// IChatConnection, so the connect and retry logic in ChatService is testable
// and this file stays a thin forwarder.
public sealed class SignalRChatConnection(HubConnection connection) : IChatConnection
{
    public ChatConnectionState State => connection.State switch
    {
        HubConnectionState.Connected => ChatConnectionState.Connected,
        HubConnectionState.Connecting => ChatConnectionState.Connecting,
        HubConnectionState.Reconnecting => ChatConnectionState.Reconnecting,
        _ => ChatConnectionState.Disconnected,
    };

    public Task StartAsync(CancellationToken cancellationToken = default) =>
        connection.StartAsync(cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken = default) =>
        connection.StopAsync(cancellationToken);

    public Task<T> InvokeAsync<T>(string method, CancellationToken cancellationToken = default) =>
        connection.InvokeAsync<T>(method, cancellationToken);

    public Task InvokeAsync(string method, CancellationToken cancellationToken = default) =>
        connection.InvokeAsync(method, cancellationToken);

    public async Task<ChannelReader<T>> StreamAsChannelAsync<T>(
        string method, object argument, CancellationToken cancellationToken = default) =>
        await connection.StreamAsChannelAsync<T>(method, argument, cancellationToken);

    public ValueTask DisposeAsync() => connection.DisposeAsync();
}

public sealed class SignalRChatConnectionFactory(ApiOptions apiOptions, SessionService session)
    : IChatConnectionFactory
{
    public IChatConnection Create()
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(apiOptions.BaseAddress, "/hubs/chat"), options =>
            {
                options.AccessTokenProvider = async () => await session.GetTokenAsync();
            })
            .WithAutomaticReconnect()
            .Build();

        return new SignalRChatConnection(connection);
    }
}
