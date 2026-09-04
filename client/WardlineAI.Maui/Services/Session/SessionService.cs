namespace WardlineAI.Maui.Services.Session;

// Owns the anonymous session: creates one on first launch, reuses the stored
// one on every launch after that, and replaces it when the API stops accepting
// it.
//
// The token is never written to a log or to Preferences — only to the platform
// keystore, through ISessionStore.
public sealed class SessionService(SessionClient client, ISessionStore store)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private StoredSession? _session;

    public string? UserId => _session?.UserId;

    // Called once at launch. Reuses the stored token if the API still accepts
    // it, taking the reissued token that GET /session hands back so a session
    // that is used never expires.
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

                // The stored token was rejected: it expired, or the API's
                // signing key changed. Either way it is dead, so drop it.
                store.Clear();
            }

            return await AdoptAsync(await client.CreateAsync(cancellationToken));
        }
        finally
        {
            _gate.Release();
        }
    }

    // The token to put on outgoing requests, creating a session if the app has
    // never had one.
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

    // Called when the API rejects the current token mid-session. Returns a
    // freshly created one.
    public async Task<string> ReplaceAsync(string rejectedToken, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            // Another request may have replaced it while this one waited.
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
