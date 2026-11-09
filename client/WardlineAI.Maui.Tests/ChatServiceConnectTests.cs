using WardlineAI.Maui.Services.Chat;

namespace WardlineAI.Maui.Tests;

// ChatService.ConnectedAsync: a retry tap has to make a real network attempt.
//
// It used to return the cached connection whenever its state was not
// Disconnected, so one stuck in Connecting, or taken over by automatic
// reconnect, came back unstarted. InvokeAsync then threw "the connection is not
// active" locally: nothing was sent, the server logged nothing, and every retry
// failed the same instant way.
public class ChatServiceConnectTests
{
    private static readonly TimeSpan ShortTimeout = TimeSpan.FromMilliseconds(300);

    [Fact]
    public async Task A_disconnected_connection_is_started()
    {
        var factory = new FakeConnectionFactory();
        await using var chat = new ChatService(factory, ShortTimeout);

        await chat.GetHistoryAsync();

        var connection = Assert.Single(factory.Created);

        Assert.Equal(1, connection.StartCount);
        Assert.Equal(ChatConnectionState.Connected, connection.State);
    }

    [Fact]
    public async Task A_connection_stuck_connecting_is_replaced_after_the_timeout()
    {
        var factory = new FakeConnectionFactory();

        // The first connection never leaves Connecting, which is where a slow
        // or failing handshake leaves it.
        factory.Configure(first => first.StaysIn(ChatConnectionState.Connecting));

        await using var chat = new ChatService(factory, ShortTimeout);

        // Puts the stuck connection in place, exactly as the first tap does.
        await Assert.ThrowsAnyAsync<Exception>(() => chat.GetHistoryAsync());

        // The retry tap.
        await chat.GetHistoryAsync();

        Assert.Equal(2, factory.Created.Count);

        var stuck = factory.Created[0];
        var fresh = factory.Created[1];

        // The stuck one was stopped and disposed, not left behind.
        Assert.True(stuck.Stopped);
        Assert.True(stuck.Disposed);

        // And the retry really tried the network.
        Assert.Equal(1, fresh.StartCount);
        Assert.Equal(ChatConnectionState.Connected, fresh.State);
    }

    [Fact]
    public async Task A_reconnecting_connection_that_never_recovers_is_replaced()
    {
        var factory = new FakeConnectionFactory();

        // Automatic reconnect has hold of it and never gets it back.
        factory.Configure(first => first.StaysIn(ChatConnectionState.Reconnecting));

        await using var chat = new ChatService(factory, ShortTimeout);

        await Assert.ThrowsAnyAsync<Exception>(() => chat.GetHistoryAsync());
        await chat.GetHistoryAsync();

        Assert.Equal(2, factory.Created.Count);
        Assert.True(factory.Created[0].Disposed);
        Assert.Equal(1, factory.Created[1].StartCount);
    }

    [Fact]
    public async Task A_connection_still_connecting_is_given_the_chance_to_finish()
    {
        var factory = new FakeConnectionFactory();

        // Connects on its own a moment after StartAsync returns, as a real
        // handshake does. It must not be torn down and rebuilt.
        factory.Configure(first => first.ConnectsAfter(TimeSpan.FromMilliseconds(50)));

        await using var chat = new ChatService(factory, ShortTimeout);

        await Assert.ThrowsAnyAsync<Exception>(() => chat.GetHistoryAsync());
        await chat.GetHistoryAsync();

        var only = Assert.Single(factory.Created);

        Assert.False(only.Disposed);
        Assert.Equal(ChatConnectionState.Connected, only.State);
    }

    [Fact]
    public async Task Two_quick_taps_build_only_one_connection()
    {
        var factory = new FakeConnectionFactory();

        // Both calls arrive while the first start is still in flight.
        factory.Configure(first => first.DelayStartBy(TimeSpan.FromMilliseconds(150)));

        await using var chat = new ChatService(factory, ShortTimeout);

        await Task.WhenAll(
            chat.GetHistoryAsync(),
            chat.GetHistoryAsync(),
            chat.GetHistoryAsync());

        var only = Assert.Single(factory.Created);

        // The gate serializes the connect path, so it is started once and the
        // other callers get the connected one.
        Assert.Equal(1, only.StartCount);
    }

    [Fact]
    public async Task An_already_connected_connection_is_reused_without_restarting()
    {
        var factory = new FakeConnectionFactory();
        await using var chat = new ChatService(factory, ShortTimeout);

        await chat.GetHistoryAsync();
        await chat.GetHistoryAsync();
        await chat.StartNewConversationAsync();

        var only = Assert.Single(factory.Created);

        Assert.Equal(1, only.StartCount);
    }

    private sealed class FakeConnectionFactory : IChatConnectionFactory
    {
        private Action<FakeConnection>? _configureFirst;

        public List<FakeConnection> Created { get; } = [];

        public void Configure(Action<FakeConnection> configureFirst) =>
            _configureFirst = configureFirst;

        public IChatConnection Create()
        {
            var connection = new FakeConnection();

            if (Created.Count == 0 && _configureFirst is { } configure)
            {
                configure(connection);
            }

            Created.Add(connection);

            return connection;
        }
    }

    private sealed class FakeConnection : IChatConnection
    {
        private ChatConnectionState? _stuckIn;
        private TimeSpan? _connectsAfter;
        private TimeSpan _startDelay = TimeSpan.Zero;

        public ChatConnectionState State { get; private set; } = ChatConnectionState.Disconnected;

        public int StartCount { get; private set; }

        public bool Stopped { get; private set; }

        public bool Disposed { get; private set; }

        // Never settles: StartAsync leaves it mid-flight and there it stays.
        public void StaysIn(ChatConnectionState state) => _stuckIn = state;

        // Settles to Connected on its own shortly after StartAsync returns.
        public void ConnectsAfter(TimeSpan delay) => _connectsAfter = delay;

        // StartAsync itself takes a while, so concurrent callers pile up on it.
        public void DelayStartBy(TimeSpan delay) => _startDelay = delay;

        public async Task StartAsync(CancellationToken cancellationToken = default)
        {
            StartCount++;

            if (_startDelay > TimeSpan.Zero)
            {
                await Task.Delay(_startDelay, cancellationToken);
            }

            if (_stuckIn is { } stuck)
            {
                State = stuck;
                return;
            }

            if (_connectsAfter is { } after)
            {
                State = ChatConnectionState.Connecting;

                _ = Task.Run(async () =>
                {
                    await Task.Delay(after, CancellationToken.None);
                    State = ChatConnectionState.Connected;
                }, CancellationToken.None);

                return;
            }

            State = ChatConnectionState.Connected;
        }

        public Task StopAsync(CancellationToken cancellationToken = default)
        {
            Stopped = true;
            State = ChatConnectionState.Disconnected;

            return Task.CompletedTask;
        }

        public Task<T> InvokeAsync<T>(string method, CancellationToken cancellationToken = default)
        {
            // Matches HubConnection: calling a method on a connection that is
            // not active throws locally, without sending anything.
            if (State != ChatConnectionState.Connected)
            {
                throw new InvalidOperationException(
                    $"The '{method}' method cannot be called if the connection is not active");
            }

            return Task.FromResult(Activator.CreateInstance<T>());
        }

        public Task InvokeAsync(string method, CancellationToken cancellationToken = default)
        {
            if (State != ChatConnectionState.Connected)
            {
                throw new InvalidOperationException(
                    $"The '{method}' method cannot be called if the connection is not active");
            }

            return Task.CompletedTask;
        }

        public Task<System.Threading.Channels.ChannelReader<T>> StreamAsChannelAsync<T>(
            string method, object argument, CancellationToken cancellationToken = default)
        {
            if (State != ChatConnectionState.Connected)
            {
                throw new InvalidOperationException(
                    $"The '{method}' method cannot be called if the connection is not active");
            }

            var channel = System.Threading.Channels.Channel.CreateUnbounded<T>();
            channel.Writer.Complete();

            return Task.FromResult(channel.Reader);
        }

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            State = ChatConnectionState.Disconnected;

            return ValueTask.CompletedTask;
        }
    }
}
