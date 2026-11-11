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

    // Forgets the stored token and the cached session, so the next launch
    // starts over as nobody in particular.
    //
    // Only ever offered to a user who has a username and password to come back
    // with (AccountPanel): for an anonymous user the stored token is the only
    // key to their own data, and clearing it would lose that data for good.
    public async Task SignOutAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            store.Clear();
            _session = null;
        }
        finally
        {
            _gate.Release();
        }
    }

    // Takes over a token the app was handed outside this class -- today only
    // POST /auth/login (AccountService). Replaces whatever was stored, so the
    // next request goes out as the account that was logged into rather than as
    // the anonymous user the app happened to be before.
    //
    // Only called after a successful login: a failed one must leave the stored
    // session alone, so nobody is locked out of their own anonymous data by
    // mistyping a password.
    public async Task<StoredSession> AdoptAsync(
        SessionResponse response, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return await AdoptAsync(response);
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
