using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

// Optional username + password accounts. Anonymous stays the default: nothing
// here is consulted until someone calls /account/claim or /auth/login.
public class AccountOptions
{
    public const string SectionName = "Accounts";

    // The display form, after trimming. Short enough to type on a phone,
    // long enough not to force collisions.
    [Range(1, 64)]
    public int MinUsernameLength { get; set; } = 3;

    [Range(1, 64)]
    public int MaxUsernameLength { get; set; } = 32;

    // No composition rules on purpose: length is the only requirement that
    // reliably buys entropy, and the rest only teaches people to write
    // "Password1!".
    [Range(8, 1024)]
    public int MinPasswordLength { get; set; } = 8;

    [Range(8, 1024)]
    public int MaxPasswordLength { get; set; } = 128;

    // PBKDF2-HMAC-SHA512 iterations (PasswordHasher<T>, IdentityV3). The
    // framework's own default is 100_000; OWASP's current figure for this PRF
    // is 210_000, which is what this is set to.
    //
    // It costs real CPU on a machine that is also running the model: measured
    // at ~140 ms per verification on a development laptop, so expect several
    // hundred milliseconds on the CPU-only VPS. That price is paid on every
    // login attempt, including the dummy verification for an unknown username,
    // which is exactly what makes the two indistinguishable. The per-IP and
    // per-username limits below are what keep the total bounded.
    //
    // Lowering it later is safe for existing accounts: every hash records the
    // iteration count it was made with, so old hashes keep verifying and are
    // re-hashed on the next successful login.
    [Range(10_000, 1_000_000)]
    public int PasswordIterationCount { get; set; } = 210_000;

    // --- lockout, keyed on the normalized username ---------------------------
    // Consecutive failures before the first lockout, and the multiplier for
    // each further block of that many failures. 5 failures -> 1 minute,
    // 10 -> 4, 15 -> 16, 20 -> 64, capped at MaxLockoutMinutes.
    [Range(1, 100)]
    public int LockoutAfterFailures { get; set; } = 5;

    [Range(1, 1440)]
    public int FirstLockoutMinutes { get; set; } = 1;

    [Range(1, 100)]
    public int LockoutEscalationFactor { get; set; } = 4;

    [Range(1, 10_080)]
    public int MaxLockoutMinutes { get; set; } = 60;

    // A username with no failures for this long is forgotten entirely, so a
    // mistyped password on Monday does not escalate anything on Friday. Also
    // what bounds the throttle's memory.
    [Range(1, 10_080)]
    public int FailureMemoryMinutes { get; set; } = 60;

    // Attempts per normalized username per window, counted whether or not the
    // account exists. The per-IP half is in RateLimitingOptions; an attacker
    // at /auth/login holds no token, so there is nothing else to key on.
    [Range(1, 10_000)]
    public int LoginAttemptsPerUsername { get; set; } = 10;

    [Range(1, 3600)]
    public int LoginUsernameWindowSeconds { get; set; } = 300;

    // The same, for the username being claimed. 409-on-taken is an existence
    // oracle, and this is what makes walking it slow.
    [Range(1, 10_000)]
    public int ClaimAttemptsPerUsername { get; set; } = 5;

    [Range(1, 3600)]
    public int ClaimUsernameWindowSeconds { get; set; } = 300;
}
