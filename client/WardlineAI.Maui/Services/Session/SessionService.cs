namespace WardlineAI.Maui.Services.Session;

public sealed class SessionService(SessionClient client, ISessionStore store)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private StoredSession? _session;

    public string? UserId => _session?.UserId;

    public async Task<StoredSession> InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var stored = _session ?? await store.ReadAsync();

            if (stored is not null)
            {
                var refreshed = await client.RefreshAsync(stored.Token, cancellationToken);

                if (refreshed is not null)
                {
                    return await AdoptAsync(refreshed);
                }

                store.Clear();
            }

            return await AdoptAsync(await client.CreateAsync(cancellationToken));
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<string> GetTokenAsync(CancellationToken cancellationToken = default)
    {
        if (_session is { } cached)
        {
            return cached.Token;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            _session ??= await store.ReadAsync();

            return _session?.Token ?? (await AdoptAsync(await client.CreateAsync(cancellationToken))).Token;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<string> ReplaceAsync(string rejectedToken, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_session is { } current && current.Token != rejectedToken)
            {
                return current.Token;
            }

            store.Clear();
            _session = null;

            return (await AdoptAsync(await client.CreateAsync(cancellationToken))).Token;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<StoredSession> AdoptAsync(SessionResponse response)
    {
        var session = new StoredSession(response.SessionToken, response.UserId);

        await store.WriteAsync(session);
        _session = session;

        return session;
    }
}
