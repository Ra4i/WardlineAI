using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Tests;

// The per-username half of the brute-force defence. No database, no HTTP: the
// clock is the only thing these need, and it is controlled.
public class CredentialThrottleTests
{
    private const string Username = "ivan";

    // --- the per-username attempt limit ------------------------------------------

    [Fact]
    public void Attempts_up_to_the_limit_are_allowed_and_the_next_one_is_not()
    {
        var (throttle, _) = Create(options => options.LoginAttemptsPerUsername = 3);

        Assert.True(throttle.TryBeginLogin(Username));
        Assert.True(throttle.TryBeginLogin(Username));
        Assert.True(throttle.TryBeginLogin(Username));
        Assert.False(throttle.TryBeginLogin(Username));
    }

    [Fact]
    public void The_window_passing_lets_a_username_try_again()
    {
        var (throttle, clock) = Create(options =>
        {
            options.LoginAttemptsPerUsername = 2;
            options.LoginUsernameWindowSeconds = 60;
        });

        Assert.True(throttle.TryBeginLogin(Username));
        Assert.True(throttle.TryBeginLogin(Username));
        Assert.False(throttle.TryBeginLogin(Username));

        clock.Advance(TimeSpan.FromSeconds(61));

        Assert.True(throttle.TryBeginLogin(Username));
    }

    [Fact]
    public void Two_usernames_have_independent_limits()
    {
        var (throttle, _) = Create(options => options.LoginAttemptsPerUsername = 1);

        Assert.True(throttle.TryBeginLogin("ivan"));
        Assert.False(throttle.TryBeginLogin("ivan"));

        Assert.True(throttle.TryBeginLogin("petar"));
    }

    [Fact]
    public void Claiming_and_logging_in_do_not_share_a_budget()
    {
        var (throttle, _) = Create(options =>
        {
            options.LoginAttemptsPerUsername = 1;
            options.ClaimAttemptsPerUsername = 1;
        });

        Assert.True(throttle.TryBeginLogin(Username));
        Assert.False(throttle.TryBeginLogin(Username));

        Assert.True(throttle.TryBeginClaim(Username));
        Assert.False(throttle.TryBeginClaim(Username));
    }

    // An attacker aiming at one account cannot escape this limit by inventing
    // names, and a name that does not exist is counted exactly like one that
    // does -- there is nothing to compare.
    [Fact]
    public void A_username_that_does_not_exist_is_limited_the_same_way()
    {
        var (throttle, _) = Create(options => options.LoginAttemptsPerUsername = 2);

        Assert.True(throttle.TryBeginLogin("no-such-person"));
        Assert.True(throttle.TryBeginLogin("no-such-person"));
        Assert.False(throttle.TryBeginLogin("no-such-person"));
    }

    // --- the escalating lockout --------------------------------------------------

    [Fact]
    public void A_username_is_not_locked_out_before_the_configured_number_of_failures()
    {
        var (throttle, _) = Create(options => options.LockoutAfterFailures = 5);

        for (var attempt = 0; attempt < 4; attempt++)
        {
            throttle.RecordFailure(Username);

            Assert.False(throttle.IsLockedOut(Username));
        }
    }

    [Fact]
    public void The_fifth_failure_locks_the_username_out()
    {
        var (throttle, _) = Create(options => options.LockoutAfterFailures = 5);

        Fail(throttle, 5);

        Assert.True(throttle.IsLockedOut(Username));
    }

    [Fact]
    public void The_lockout_ends_when_its_window_has_passed()
    {
        var (throttle, clock) = Create(options =>
        {
            options.LockoutAfterFailures = 5;
            options.FirstLockoutMinutes = 1;
        });

        Fail(throttle, 5);
        Assert.True(throttle.IsLockedOut(Username));

        clock.Advance(TimeSpan.FromSeconds(59));
        Assert.True(throttle.IsLockedOut(Username));

        clock.Advance(TimeSpan.FromSeconds(2));
        Assert.False(throttle.IsLockedOut(Username));
    }

    [Fact]
    public void Each_further_block_of_failures_locks_for_longer()
    {
        var (throttle, clock) = Create(options =>
        {
            options.LockoutAfterFailures = 5;
            options.FirstLockoutMinutes = 1;
            options.LockoutEscalationFactor = 4;
            options.MaxLockoutMinutes = 60;
            options.FailureMemoryMinutes = 600;
        });

        // 5 failures: one minute.
        Fail(throttle, 5);
        Assert.Equal(TimeSpan.FromMinutes(1), MeasureLockout(throttle, clock));

        // 5 more: four minutes.
        Fail(throttle, 5);
        Assert.Equal(TimeSpan.FromMinutes(4), MeasureLockout(throttle, clock));

        // 5 more: sixteen.
        Fail(throttle, 5);
        Assert.Equal(TimeSpan.FromMinutes(16), MeasureLockout(throttle, clock));
    }

    [Fact]
    public void The_lockout_never_grows_past_the_configured_maximum()
    {
        var (throttle, clock) = Create(options =>
        {
            options.LockoutAfterFailures = 2;
            options.FirstLockoutMinutes = 1;
            options.LockoutEscalationFactor = 10;
            options.MaxLockoutMinutes = 5;
            options.FailureMemoryMinutes = 10_000;
        });

        for (var block = 0; block < 10; block++)
        {
            Fail(throttle, 2);

            Assert.True(MeasureLockout(throttle, clock) <= TimeSpan.FromMinutes(5));
        }
    }

    [Fact]
    public void A_successful_login_clears_the_failures_so_the_next_mistake_starts_over()
    {
        var (throttle, _) = Create(options => options.LockoutAfterFailures = 5);

        Fail(throttle, 4);
        throttle.RecordSuccess(Username);

        Fail(throttle, 4);

        Assert.False(throttle.IsLockedOut(Username));
    }

    // A mistyped password weeks ago must not count towards a lockout today.
    [Fact]
    public void Failures_older_than_the_memory_window_are_forgotten()
    {
        var (throttle, clock) = Create(options =>
        {
            options.LockoutAfterFailures = 5;
            options.FailureMemoryMinutes = 60;
        });

        Fail(throttle, 4);

        clock.Advance(TimeSpan.FromMinutes(61));

        Fail(throttle, 4);

        Assert.False(throttle.IsLockedOut(Username));
    }

    [Fact]
    public void A_lockout_on_one_username_leaves_every_other_username_alone()
    {
        var (throttle, _) = Create(options => options.LockoutAfterFailures = 2);

        Fail(throttle, 2);

        Assert.True(throttle.IsLockedOut("ivan"));
        Assert.False(throttle.IsLockedOut("petar"));
    }

    // The lockout is keyed on the name whether or not an account has it, so the
    // fact that a name can be locked out says nothing about it existing.
    [Fact]
    public void A_username_that_does_not_exist_can_be_locked_out_too()
    {
        var (throttle, _) = Create(options => options.LockoutAfterFailures = 2);

        throttle.RecordFailure("no-such-person");
        throttle.RecordFailure("no-such-person");

        Assert.True(throttle.IsLockedOut("no-such-person"));
    }

    // Without pruning, one request per invented name would grow the map without
    // limit. Checked through behaviour: an entry that can no longer affect any
    // answer is gone, so its budget is fresh.
    [Fact]
    public void Entries_that_can_no_longer_matter_are_forgotten_rather_than_kept()
    {
        var (throttle, clock) = Create(options =>
        {
            options.LoginAttemptsPerUsername = 1;
            options.LoginUsernameWindowSeconds = 60;
            options.FailureMemoryMinutes = 1;
            options.LockoutAfterFailures = 100;
        });

        for (var i = 0; i < 100; i++)
        {
            Assert.True(throttle.TryBeginLogin($"invented-{i}"));
        }

        clock.Advance(TimeSpan.FromMinutes(5));

        // Past every window, so the first name is a stranger again.
        Assert.True(throttle.TryBeginLogin("invented-0"));
    }

    private static void Fail(CredentialThrottle throttle, int times)
    {
        for (var attempt = 0; attempt < times; attempt++)
        {
            throttle.RecordFailure(Username);
        }
    }

    // Steps the clock a minute at a time until the lockout lifts, and reports
    // how long that took.
    private static TimeSpan MeasureLockout(CredentialThrottle throttle, AdjustableTimeProvider clock)
    {
        var waited = TimeSpan.Zero;

        while (throttle.IsLockedOut(Username) && waited < TimeSpan.FromHours(24))
        {
            clock.Advance(TimeSpan.FromMinutes(1));
            waited += TimeSpan.FromMinutes(1);
        }

        return waited;
    }

    private static (CredentialThrottle Throttle, AdjustableTimeProvider Clock) Create(
        Action<AccountOptions>? configure = null)
    {
        var options = new AccountOptions();
        configure?.Invoke(options);

        var clock = new AdjustableTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));

        return (new CredentialThrottle(Options.Create(options), clock), clock);
    }

    private sealed class AdjustableTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
