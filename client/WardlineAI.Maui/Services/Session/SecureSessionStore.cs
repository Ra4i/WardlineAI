namespace WardlineAI.Maui.Services.Session;

// Keeps the session token in the platform keystore (Android Keychain /
// iOS Keychain) rather than in Preferences, which is plain text on disk.
public sealed class SecureSessionStore : ISessionStore
{
    private const string TokenKey = "wardlineai.session.token";
    private const string UserIdKey = "wardlineai.session.user_id";

    public async Task<StoredSession?> ReadAsync()
    {
        // A keystore read can fail after an OS restore or a keystore reset. That
        // is recoverable — the caller just starts a new anonymous session — so
        // it must not take the app down on launch.
        try
        {
            var token = await SecureStorage.Default.GetAsync(TokenKey);
            var userId = await SecureStorage.Default.GetAsync(UserIdKey);

            return string.IsNullOrEmpty(token) || string.IsNullOrEmpty(userId)
                ? null
                : new StoredSession(token, userId);
        }
        catch (Exception)
        {
            Clear();
            return null;
        }
    }

    public async Task WriteAsync(StoredSession session)
    {
        await SecureStorage.Default.SetAsync(TokenKey, session.Token);
        await SecureStorage.Default.SetAsync(UserIdKey, session.UserId);
    }

    public void Clear()
    {
        SecureStorage.Default.Remove(TokenKey);
        SecureStorage.Default.Remove(UserIdKey);
    }
}
