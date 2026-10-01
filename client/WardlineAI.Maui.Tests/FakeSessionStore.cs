
namespace WardlineAI.Maui.Tests;

public sealed class FakeSessionStore : ISessionStore
{
    private StoredSession? _session;

    public int Writes { get; private set; }

    public int Clears { get; private set; }

    public Task<StoredSession?> ReadAsync() => Task.FromResult(_session);

    public Task WriteAsync(StoredSession session)
    {
        _session = session;
        Writes++;

        return Task.CompletedTask;
    }

    public void Clear()
    {
        _session = null;
        Clears++;
    }
}
