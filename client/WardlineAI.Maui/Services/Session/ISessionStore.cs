namespace WardlineAI.Maui.Services.Session;

public interface ISessionStore
{
    Task<StoredSession?> ReadAsync();

    Task WriteAsync(StoredSession session);

    void Clear();
}

public sealed record StoredSession(string Token, string UserId);
