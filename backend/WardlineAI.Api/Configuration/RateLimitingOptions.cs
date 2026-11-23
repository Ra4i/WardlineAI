using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

public class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    [Range(1, 1_000_000)]
    public int DefaultPermitLimit { get; set; } = 120;

    [Range(1, 3600)]
    public int DefaultWindowSeconds { get; set; } = 60;

    [Range(1, 1_000_000)]
    public int SosPermitLimit { get; set; } = 20;

    [Range(1, 3600)]
    public int SosWindowSeconds { get; set; } = 300;

    [Range(1, 1_000_000)]
    public int ChatPermitLimit { get; set; } = 30;

    [Range(1, 3600)]
    public int ChatWindowSeconds { get; set; } = 60;

    // POST /session creates a user row for every call and needs no token, so it
    // gets its own, stricter limit per client IP.
    [Range(1, 1_000_000)]
    public int SessionPermitLimit { get; set; } = 10;

    [Range(1, 3600)]
    public int SessionWindowSeconds { get; set; } = 60;

    // /auth/login and /account/claim take a password, so each attempt costs a
    // PBKDF2 verification (Accounts:PasswordIterationCount) whether or not the
    // username exists. Keyed by client IP, like the session limit; the
    // per-username half lives in AccountOptions, because the username is only
    // known once the body has been read.
    [Range(1, 1_000_000)]
    public int LoginPermitLimit { get; set; } = 10;

    [Range(1, 3600)]
    public int LoginWindowSeconds { get; set; } = 300;

    [Range(0, 1000)]
    public int QueueLimit { get; set; } = 5;
}
