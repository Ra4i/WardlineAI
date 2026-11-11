using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Accounts;

// The half of the brute-force defence that is keyed on the normalized username
// rather than the client address. /auth/login takes no token, so there is
// nothing else to key on, and the IP half (RateLimiting:LoginPermitLimit, an
// ASP.NET Core rate-limiting policy) is defeated by anyone with more than one
// address. Keyed whether or not the account exists, so neither the limit nor
// the lockout says anything about which usernames are real.
//
// In memory, like ChatRateLimiter, and for the same reason: there is one API
// process behind Caddy. The cost is that a restart forgets every lockout and
// every attempt count. For a deliberate attack that is a real weakness -- it is
// an attacker-triggerable reset only if they can also restart the process,
// which they cannot, but it does mean a deploy clears the slate.
public sealed class CredentialThrottle(IOptions<AccountOptions> options, TimeProvider clock)
{
    private static readonly TimeSpan PruneInterval = TimeSpan.FromMinutes(1);

    private readonly AccountOptions _options = options.Value;

    private readonly ConcurrentDictionary<string, Attempts> _login = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Attempts> _claim = new(StringComparer.Ordinal);

    // Ticks rather than a DateTimeOffset: this is read and written from several
    // request threads, and a long is what can be exchanged atomically.
    private long _lastPrunedTicks;

    // Attempts per username per window, counted whether they succeed or fail.
    public bool TryBeginLogin(string normalizedUsername) =>
        TryBegin(
            _login,
            normalizedUsername,
            _options.LoginAttemptsPerUsername,
            TimeSpan.FromSeconds(_options.LoginUsernameWindowSeconds));

    public bool TryBeginClaim(string normalizedUsername) =>
        TryBegin(
            _claim,
            normalizedUsername,
            _options.ClaimAttemptsPerUsername,
            TimeSpan.FromSeconds(_options.ClaimUsernameWindowSeconds));

    // True while this username is locked out. The caller answers with the same
    // generic failure it uses for a wrong password, so a lockout does not
    // announce itself either.
    public bool IsLockedOut(string normalizedUsername)
    {
        Prune();

        return _login.TryGetValue(normalizedUsername, out var attempts)
            && attempts.LockedUntil > clock.GetUtcNow();
    }

    public void RecordFailure(string normalizedUsername)
    {
        var now = clock.GetUtcNow();

        _login.AddOrUpdate(
            normalizedUsername,
            _ => Escalate(new Attempts(), now),
            (_, existing) => Escalate(existing, now));

        Prune();
    }

    public void RecordSuccess(string normalizedUsername) => _login.TryRemove(normalizedUsername, out _);

    private Attempts Escalate(Attempts attempts, DateTimeOffset now)
    {
        // Failures older than the memory window are not held against anyone.
        var failures = attempts.LastFailureAt + TimeSpan.FromMinutes(_options.FailureMemoryMinutes) < now
            ? 1
            : attempts.Failures + 1;

        var lockedUntil = attempts.LockedUntil;

        // Lock on every further whole block of LockoutAfterFailures, so the
        // duration grows while the attempt count does.
        if (failures >= _options.LockoutAfterFailures
            && failures % _options.LockoutAfterFailures == 0)
        {
            var blocks = failures / _options.LockoutAfterFailures;

            lockedUntil = now + LockoutFor(blocks);
        }

        return attempts with
        {
            Failures = failures,
            LastFailureAt = now,
            LockedUntil = lockedUntil,
        };
    }

    // The first block locks for FirstLockoutMinutes and each further one
    // multiplies that by LockoutEscalationFactor, up to MaxLockoutMinutes.
    private TimeSpan LockoutFor(int blocks)
    {
        var minutes = (double)_options.FirstLockoutMinutes;

        for (var block = 1; block < blocks && minutes < _options.MaxLockoutMinutes; block++)
        {
            minutes *= _options.LockoutEscalationFactor;
        }

        return TimeSpan.FromMinutes(Math.Min(minutes, _options.MaxLockoutMinutes));
    }

    private bool TryBegin(
        ConcurrentDictionary<string, Attempts> attempts,
        string normalizedUsername,
        int permitLimit,
        TimeSpan window)
    {
        Prune();

        var now = clock.GetUtcNow();

        var updated = attempts.AddOrUpdate(
            normalizedUsername,
            _ => new Attempts { WindowStartedAt = now, InWindow = 1 },
            (_, existing) => existing.WindowStartedAt + window < now
                ? existing with { WindowStartedAt = now, InWindow = 1 }
                : existing with { InWindow = existing.InWindow + 1 });

        return updated.InWindow <= permitLimit;
    }

    // Keeps both maps bounded: without this, one request per invented username
    // would grow them without limit. Entries are dropped once they can no
    // longer affect an answer -- no live lockout, no failure inside the memory
    // window, and no counted attempt inside the longer of the two windows.
    private void Prune()
    {
        var now = clock.GetUtcNow();

        var previous = Interlocked.Read(ref _lastPrunedTicks);

        if (now.UtcTicks - previous < PruneInterval.Ticks)
        {
            return;
        }

        // Whoever wins the exchange does the sweep; the others carry on.
        if (Interlocked.CompareExchange(ref _lastPrunedTicks, now.UtcTicks, previous) != previous)
        {
            return;
        }

        Prune(_login, now, TimeSpan.FromSeconds(_options.LoginUsernameWindowSeconds));
        Prune(_claim, now, TimeSpan.FromSeconds(_options.ClaimUsernameWindowSeconds));
    }

    private void Prune(ConcurrentDictionary<string, Attempts> attempts, DateTimeOffset now, TimeSpan window)
    {
        var memory = TimeSpan.FromMinutes(_options.FailureMemoryMinutes);

        foreach (var (key, value) in attempts)
        {
            var expired = value.LockedUntil <= now
                && value.LastFailureAt + memory < now
                && value.WindowStartedAt + window < now;

            if (expired)
            {
                attempts.TryRemove(key, out _);
            }
        }
    }

    private readonly record struct Attempts
    {
        public int Failures { get; init; }

        public DateTimeOffset LastFailureAt { get; init; }

        public DateTimeOffset LockedUntil { get; init; }

        public DateTimeOffset WindowStartedAt { get; init; }

        public int InWindow { get; init; }
    }
}
