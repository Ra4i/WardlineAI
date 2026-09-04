namespace WardlineAI.Api.Contracts.Session;

// The entire result of authenticating with WardlineAI. There is no profile, no
// email and no password: UserId is an opaque GUID, and SessionToken is a bearer
// token carrying only that id and its validity window.
public sealed record SessionResponse(string SessionToken, string UserId, DateTimeOffset ExpiresAt);
