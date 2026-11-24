namespace WardlineAI.Maui.Services.PeerChat;

public enum PeerChatState
{
    // Not opened yet.
    Closed,

    // The one-time notice, shown before anything is loaded or polled.
    Notice,

    Loading,

    Ready,

    // 403: this person is not in parent mode.
    NotAParent,

    // 404: switched off on the server.
    Unavailable,

    // The first load failed and there is nothing to show.
    Failed,
}

// What the parents' chat screen shows and does, kept out of the page so it can
// be run without a device. The screen calls OpenAsync when it appears and
// CloseAsync when it goes: polling runs between the two and nowhere else.
public sealed class PeerChatPanel
{
    // How often the screen asks for new messages while it is open.
    public static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    // Every this many polls the whole latest page is fetched instead of just
    // what is newer, because "newer than the last id" can never say that a
    // message was hidden or deleted since.
    public const int FullRefreshEvery = 6;

    // The most messages kept in memory; older ones scroll off.
    private const int KeepMessages = 100;

    private readonly PeerChatService _service;
    private readonly ProfileService _profile;
    private readonly IPeerChatNoticeStore _notice;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;

    private readonly List<PeerChatMessage> _messages = [];

    private CancellationTokenSource? _polling;
    private Task _loop = Task.CompletedTask;
    private TaskCompletionSource _firstPoll = new();
    private int _retentionDays;
    private int _pollsSinceFullRefresh;
    private int _generation;
    private readonly HashSet<long> _reported = [];

    public PeerChatPanel(
        PeerChatService service,
        ProfileService profile,
        IPeerChatNoticeStore notice,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _service = service;
        _profile = profile;
        _notice = notice;
        _delay = delay ?? Task.Delay;
    }

    public event Action? Changed;

    public PeerChatState State { get; private set; } = PeerChatState.Closed;

    public IReadOnlyList<PeerChatMessage> Messages => _messages;

    // A line to show above the input: why the last send, report or poll did not work.
    public string? Status { get; private set; }

    public IReadOnlyList<string> NoticeLines => PeerChatLabels.NoticeLines(_retentionDays);

    public bool IsPolling => _polling is { IsCancellationRequested: false };

    public bool CanWrite => State == PeerChatState.Ready;

    // The screen appeared.
    public async Task OpenAsync()
    {
        if (State is PeerChatState.Notice or PeerChatState.Loading || IsPolling)
        {
            return;
        }

        var generation = _generation;

        SetState(PeerChatState.Loading);

        try
        {
            var profile = await _profile.GetAsync();

            // The screen went away while this was loading: do not start anything.
            if (generation != _generation)
            {
                return;
            }

            _retentionDays = profile.PeerChatRetentionDays;

            if (!profile.PeerChatEnabled)
            {
                SetState(PeerChatState.Unavailable);

                return;
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            if (generation == _generation)
            {
                Fail(PeerChatLabels.NoConnection);
            }

            return;
        }

        if (!_notice.HasAcknowledged)
        {
            SetState(PeerChatState.Notice);

            return;
        }

        StartPolling();

        // The first load is part of opening: the caller sees the result of it.
        await _firstPoll.Task;
    }

    // "Разбирам" on the notice: remembered on the device, then the chat opens.
    public void Acknowledge()
    {
        if (State != PeerChatState.Notice)
        {
            return;
        }

        _notice.MarkAcknowledged();

        SetState(PeerChatState.Loading);
        StartPolling();
    }

    // The screen went away: no further request is made after this returns.
    public async Task CloseAsync()
    {
        _generation++;

        var polling = _polling;

        if (polling is null)
        {
            return;
        }

        _polling = null;
        await polling.CancelAsync();

        try
        {
            await _loop;
        }
        catch (OperationCanceledException)
        {
        }

        polling.Dispose();

        // Reopening starts from the notice check and a fresh load.
        if (State is PeerChatState.Ready or PeerChatState.Loading or PeerChatState.Failed)
        {
            State = PeerChatState.Closed;
        }
    }

    public async Task RetryAsync()
    {
        await CloseAsync();

        State = PeerChatState.Closed;

        await OpenAsync();
    }

    // Returns true when the message was accepted.
    public async Task<bool> SendAsync(string? text)
    {
        if (!CanWrite)
        {
            return false;
        }

        var trimmed = text?.Trim() ?? string.Empty;

        if (trimmed.Length == 0)
        {
            SetStatus(PeerChatLabels.EmptyMessage);

            return false;
        }

        if (trimmed.Length > PeerChatLabels.MaxMessageLength)
        {
            SetStatus(string.Format(PeerChatLabels.TooLong, PeerChatLabels.MaxMessageLength));

            return false;
        }

        try
        {
            var sent = await _service.SendMessageAsync(trimmed);

            Merge([sent]);
            SetStatus(null);

            return true;
        }
        catch (PeerChatException exception)
        {
            Handle(exception, PeerChatLabels.SendFailed);

            return false;
        }
    }

    // Returns true when the report went through; the message disappears from
    // the list either way it is gone from the server.
    public async Task<bool> ReportAsync(long messageId)
    {
        if (!CanWrite)
        {
            return false;
        }

        try
        {
            await _service.ReportAsync(messageId);

            Remove(messageId);
            SetStatus(PeerChatLabels.Reported);

            return true;
        }
        catch (PeerChatException exception) when (exception.Failure == PeerChatFailure.Rejected)
        {
            // Your own message: nothing to report, and nothing was hidden.
            SetStatus(exception.Message);

            return false;
        }
        catch (PeerChatException exception)
        {
            Handle(exception, PeerChatLabels.ReportFailed);

            return false;
        }
    }

    // One poll. The loop calls it; it is public so a screen can refresh on demand.
    public async Task PollOnceAsync(CancellationToken cancellationToken = default)
    {
        var full = State != PeerChatState.Ready
            || _messages.Count == 0
            || ++_pollsSinceFullRefresh >= FullRefreshEvery;

        try
        {
            var received = await _service.GetAsync(
                full ? null : _messages[^1].Id, cancellationToken);

            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            if (full)
            {
                _pollsSinceFullRefresh = 0;
                _messages.Clear();
            }

            Merge(received);

            if (State != PeerChatState.Ready)
            {
                State = PeerChatState.Ready;
            }

            if (Status == PeerChatLabels.NoConnection)
            {
                Status = null;
            }

            Raise();
        }
        catch (PeerChatException exception)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            Handle(exception, PeerChatLabels.NoConnection);
        }
    }

    private void StartPolling()
    {
        var polling = new CancellationTokenSource();

        _polling = polling;
        _pollsSinceFullRefresh = 0;
        _firstPoll = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _loop = RunAsync(polling.Token, _firstPoll);
    }

    private async Task RunAsync(CancellationToken cancellationToken, TaskCompletionSource firstPoll)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await PollOnceAsync(cancellationToken);

                firstPoll.TrySetResult();

                if (State is PeerChatState.NotAParent or PeerChatState.Unavailable)
                {
                    return;
                }

                await _delay(PollInterval, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            // Also when it never got that far (cancelled, or failed), so that
            // nobody waits on a first load that is not coming.
            firstPoll.TrySetResult();
        }
    }

    private void Handle(PeerChatException exception, string fallback)
    {
        switch (exception.Failure)
        {
            case PeerChatFailure.NotAParent:
                Stop();
                SetState(PeerChatState.NotAParent);
                break;

            case PeerChatFailure.Unavailable:
                Stop();
                SetState(PeerChatState.Unavailable);
                break;

            case PeerChatFailure.Unreachable when State != PeerChatState.Ready:
                // Nothing to show yet: say so and let the person retry.
                Stop();
                SetStatus(exception.Message);
                SetState(PeerChatState.Failed);
                break;

            default:
                SetStatus(string.IsNullOrWhiteSpace(exception.Message) ? fallback : exception.Message);
                break;
        }
    }

    // Stops the loop from inside it or from a handler; CloseAsync still cleans up.
    private void Stop() => _polling?.Cancel();

    private void Merge(IReadOnlyList<PeerChatMessage> received)
    {
        foreach (var message in received)
        {
            if (!_reported.Contains(message.Id) && _messages.All(existing => existing.Id != message.Id))
            {
                _messages.Add(message);
            }
        }

        _messages.Sort((left, right) => left.Id.CompareTo(right.Id));

        if (_messages.Count > KeepMessages)
        {
            _messages.RemoveRange(0, _messages.Count - KeepMessages);
        }

        Raise();
    }

    private void Remove(long messageId)
    {
        // Remembered, so the next full refresh does not bring back a message
        // this person has reported but others have not yet hidden.
        _reported.Add(messageId);
        _messages.RemoveAll(message => message.Id == messageId);

        Raise();
    }

    private void Fail(string message)
    {
        Status = message;

        SetState(PeerChatState.Failed);
    }

    private void SetStatus(string? message)
    {
        Status = message;

        Raise();
    }

    private void SetState(PeerChatState state)
    {
        State = state;

        Raise();
    }

    private void Raise() => Changed?.Invoke();
}
