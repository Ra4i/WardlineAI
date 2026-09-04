namespace WardlineAI.Maui.Services.Session;

// The seam over SecureStorage. Everything session-related depends on this
// rather than on the static SecureStorage API, so the persistence rules can be
// exercised without a device.
public interface ISessionStore
{
    Task<StoredSession?> ReadAsync();

    Task WriteAsync(StoredSession session);

    void Clear();
}

public sealed record StoredSession(string Token, string UserId);
