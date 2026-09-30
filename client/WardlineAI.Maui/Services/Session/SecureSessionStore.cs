namespace WardlineAI.Maui.Services.Session;

public sealed class SecureSessionStore : ISessionStore
{
    private const string TokenKey = "wardlineai.session.token";
    private const string UserIdKey = "wardlineai.session.user_id";

    public async Task<StoredSession?> ReadAsync()
    {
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
