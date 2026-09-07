using Microsoft.AspNetCore.SignalR.Client;
using WardlineAI.Maui.Services.Session;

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
    // an account that has never chatted gets back an empty list.
    public async Task<IReadOnlyList<ChatMessage>> GetHistoryAsync(CancellationToken cancellationToken = default) =>
        await InvokeAsync<List<ChatMessage>>("GetHistory", [], () => [], cancellationToken);

    // What the guided conversation looks like right now — the options to
    // render beneath whatever GetHistory's last row already showed, without
    // moving the conversation forward or writing anything down. Safe to call
    // on every OnAppearing, including for a conversation that has never
    // started: its reply is then the flow's own opening line, which
    // GetHistory never returns because nothing has been sent yet.
    public Task<ChatTurn> GetCurrentTurnAsync(CancellationToken cancellationToken = default) =>
        InvokeAsync<ChatTurn>("GetCurrentTurn", [], ChatTurn.Error, cancellationToken);

    // One turn: text is what to show and store as the user's own message —
    // an offered option's label, or free text they typed — and optionId is
    // set only for a tapped option, so the hub knows to advance the flow by
    // it rather than treat text as something typed.
    //
    // A failure — the connection itself, or the hub reporting the AI service
    // could not answer — surfaces as a ChatTurn with IsError rather than a
    // thrown exception reaching the caller mid-render, so the screen can
    // show its own calm wording and the crisis-resources link in exactly the
    // same place a real reply would have appeared.
    public Task<ChatTurn> SendMessageAsync(
        string text, string? optionId, CancellationToken cancellationToken = default) =>
        InvokeAsync<ChatTurn>("SendMessage", [text, optionId], ChatTurn.Error, cancellationToken);

    private async Task<T> InvokeAsync<T>(
        string method, object?[] args, Func<T> onFailure, CancellationToken cancellationToken)
    {
        try
        {
            var connection = await ConnectedAsync(cancellationToken);
            var result = await connection.InvokeCoreAsync(method, typeof(T), args, cancellationToken);

            return (T)result!;
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return onFailure();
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
