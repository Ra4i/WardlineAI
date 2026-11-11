using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;

namespace WardlineAI.Api.Tests;

[Collection(nameof(PostgresCollection))]
public class AccountEndpointTests(PostgresFixture fixture)
{
    private const string Password = "a-good-enough-password";

    // --- POST /account/claim -----------------------------------------------------

    [Fact]
    public async Task Claiming_a_username_keeps_the_caller_on_the_same_user_row()
    {
        using var factory = CreateFactory();

        var session = await AnonymousSessionAsync(factory);
        var client = SignedIn(factory, session.SessionToken);

        var username = UniqueUsername();
        var response = await client.PostAsJsonAsync("/account/claim", Credentials(username, Password));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var account = await response.Content.ReadFromJsonAsync<AccountResponse>();
        Assert.NotNull(account);
        Assert.Equal(session.UserId, account.UserId);
        Assert.Equal(username, account.Username);

        await using var context = fixture.CreateContext();
        var user = await context.Users.SingleAsync(u => u.Id == Guid.Parse(session.UserId));

        Assert.Equal(username, user.Username);
        Assert.Equal(username.ToLowerInvariant(), user.NormalizedUsername);
        Assert.NotNull(user.PasswordHash);
    }

    [Fact]
    public async Task The_stored_hash_is_not_the_password()
    {
        using var factory = CreateFactory();

        var session = await AnonymousSessionAsync(factory);
        await ClaimAsync(factory, session.SessionToken, UniqueUsername(), Password);

        await using var context = fixture.CreateContext();
        var hash = (await context.Users.SingleAsync(u => u.Id == Guid.Parse(session.UserId))).PasswordHash!;

        Assert.DoesNotContain(Password, hash, StringComparison.Ordinal);
        Assert.DoesNotContain(
            Convert.ToBase64String(Encoding.UTF8.GetBytes(Password)), hash, StringComparison.Ordinal);

        // The IdentityV3 payload, not a digest of our own.
        Assert.Equal(61, Convert.FromBase64String(hash).Length);
    }

    [Fact]
    public async Task A_username_somebody_else_has_is_refused_with_409()
    {
        using var factory = CreateFactory();

        var username = UniqueUsername();

        var first = await AnonymousSessionAsync(factory);
        Assert.Equal(HttpStatusCode.OK, (await ClaimRawAsync(factory, first.SessionToken, username, Password)).StatusCode);

        var second = await AnonymousSessionAsync(factory);
        var response = await ClaimRawAsync(factory, second.SessionToken, username, Password);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var error = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error");
        Assert.Equal("username_taken", error.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(error.GetProperty("message").GetString()));

        // The loser keeps its anonymous row untouched.
        await using var context = fixture.CreateContext();
        var user = await context.Users.SingleAsync(u => u.Id == Guid.Parse(second.UserId));
        Assert.Null(user.Username);
        Assert.Null(user.NormalizedUsername);
        Assert.Null(user.PasswordHash);
    }

    // Normalization is what decides "somebody else has it", so a different
    // spelling of the same name is the same name.
    [Theory]
    [InlineData(Spelling.Upper)]
    [InlineData(Spelling.Padded)]
    [InlineData(Spelling.Mixed)]
    public async Task A_different_spelling_of_a_taken_username_is_the_same_username(Spelling spelling)
    {
        using var factory = CreateFactory();

        var taken = UniqueUsername();

        var first = await AnonymousSessionAsync(factory);
        await ClaimAsync(factory, first.SessionToken, taken, Password);

        var variant = spelling switch
        {
            Spelling.Upper => taken.ToUpperInvariant(),
            Spelling.Padded => $"  {taken}  ",
            _ => string.Concat(taken.Select((c, i) => i % 2 == 0 ? char.ToUpperInvariant(c) : c)),
        };

        var second = await AnonymousSessionAsync(factory);
        var response = await ClaimRawAsync(factory, second.SessionToken, variant, Password);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    public enum Spelling
    {
        Upper,
        Padded,
        Mixed,
    }

    // Both refusals are 409s, and they mean different things to whoever is
    // looking at the screen, so each carries its own code.
    [Fact]
    public async Task Claiming_twice_from_the_same_user_is_refused_with_its_own_409_code()
    {
        using var factory = CreateFactory();

        var session = await AnonymousSessionAsync(factory);
        await ClaimAsync(factory, session.SessionToken, UniqueUsername(), Password);

        var response = await ClaimRawAsync(factory, session.SessionToken, UniqueUsername(), Password);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var error = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error");
        Assert.Equal("credentials_already_set", error.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Claiming_twice_leaves_the_first_username_and_password_working()
    {
        using var factory = CreateFactory();

        var username = UniqueUsername();
        var session = await AnonymousSessionAsync(factory);
        await ClaimAsync(factory, session.SessionToken, username, Password);

        await ClaimRawAsync(factory, session.SessionToken, UniqueUsername(), "a-different-password");

        var login = await LoginRawAsync(factory, username, Password);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task Claiming_without_a_token_is_401_and_changes_nothing()
    {
        using var factory = CreateFactory();

        await using var context = fixture.CreateContext();
        var before = await context.Users.CountAsync(u => u.NormalizedUsername != null);

        var response = await factory.CreateClient()
            .PostAsJsonAsync("/account/claim", Credentials(UniqueUsername(), Password));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(before, await context.Users.CountAsync(u => u.NormalizedUsername != null));
    }

    [Theory]
    [InlineData("ab", "a-good-enough-password", "username too short")]
    [InlineData("ivan petrov", "a-good-enough-password", "space in username")]
    [InlineData("ivan@example.com", "a-good-enough-password", "at sign in username")]
    [InlineData("", "a-good-enough-password", "empty username")]
    [InlineData("validname", "short", "password too short")]
    [InlineData("validname", "", "empty password")]
    public async Task A_claim_that_breaks_the_policy_is_400_and_stores_nothing(
        string username, string password, string why)
    {
        using var factory = CreateFactory();

        var session = await AnonymousSessionAsync(factory);
        var response = await ClaimRawAsync(factory, session.SessionToken, username, password);

        Assert.True(
            response.StatusCode == HttpStatusCode.BadRequest,
            $"Expected 400 for {why}, got {(int)response.StatusCode}.");

        var error = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error");
        Assert.Equal("validation_error", error.GetProperty("code").GetString());

        // Never the password back.
        if (password.Length > 0)
        {
            Assert.DoesNotContain(password, error.GetProperty("message").GetString()!, StringComparison.Ordinal);
        }

        await using var context = fixture.CreateContext();
        var user = await context.Users.SingleAsync(u => u.Id == Guid.Parse(session.UserId));
        Assert.Null(user.PasswordHash);
    }

    [Fact]
    public async Task A_password_of_exactly_the_minimum_length_is_accepted()
    {
        using var factory = CreateFactory();

        var session = await AnonymousSessionAsync(factory);

        Assert.Equal(
            HttpStatusCode.OK,
            (await ClaimRawAsync(factory, session.SessionToken, UniqueUsername(), "12345678")).StatusCode);
    }

    [Fact]
    public async Task A_cyrillic_username_is_accepted_and_matched_case_insensitively()
    {
        using var factory = CreateFactory();

        var username = "Иван" + Guid.NewGuid().ToString("N")[..6];

        var session = await AnonymousSessionAsync(factory);
        await ClaimAsync(factory, session.SessionToken, username, Password);

        var login = await LoginAsync(factory, username.ToUpperInvariant(), Password);

        Assert.Equal(session.UserId, login.UserId);
    }

    // --- GET /account ------------------------------------------------------------

    [Fact]
    public async Task An_anonymous_user_reports_no_username()
    {
        using var factory = CreateFactory();

        var session = await AnonymousSessionAsync(factory);
        var client = SignedIn(factory, session.SessionToken);

        var account = await client.GetFromJsonAsync<AccountResponse>("/account");

        Assert.NotNull(account);
        Assert.Equal(session.UserId, account.UserId);
        Assert.Null(account.Username);
    }

    [Fact]
    public async Task A_claimed_user_reports_the_username_as_it_was_typed()
    {
        using var factory = CreateFactory();

        var username = "Ivan" + Guid.NewGuid().ToString("N")[..6];

        var session = await AnonymousSessionAsync(factory);
        await ClaimAsync(factory, session.SessionToken, username, Password);

        var account = await SignedIn(factory, session.SessionToken)
            .GetFromJsonAsync<AccountResponse>("/account");

        Assert.Equal(username, account!.Username);
    }

    // --- POST /auth/login --------------------------------------------------------

    [Fact]
    public async Task Logging_in_returns_a_token_for_the_same_user_the_claim_was_made_on()
    {
        using var factory = CreateFactory();

        var username = UniqueUsername();
        var session = await AnonymousSessionAsync(factory);
        await ClaimAsync(factory, session.SessionToken, username, Password);

        var login = await LoginAsync(factory, username, Password);

        Assert.Equal(session.UserId, login.UserId);
        Assert.NotEmpty(login.SessionToken);
        Assert.True(login.ExpiresAt > DateTimeOffset.UtcNow.AddDays(30));
    }

    // The claim shape must be identical to POST /session's, so that nothing
    // downstream can tell the two tokens apart.
    [Fact]
    public async Task A_login_token_carries_exactly_the_claims_a_session_token_does()
    {
        using var factory = CreateFactory();

        var username = UniqueUsername();
        var session = await AnonymousSessionAsync(factory);
        await ClaimAsync(factory, session.SessionToken, username, Password);

        var login = await LoginAsync(factory, username, Password);

        var anonymous = new JsonWebToken(session.SessionToken);
        var authenticated = new JsonWebToken(login.SessionToken);

        Assert.Equal(
            anonymous.Claims.Select(claim => claim.Type).Distinct().Order(),
            authenticated.Claims.Select(claim => claim.Type).Distinct().Order());

        Assert.Equal(session.UserId, authenticated.Subject);
    }

    [Fact]
    public async Task A_login_token_opens_the_same_users_data()
    {
        using var factory = CreateFactory();

        var username = UniqueUsername();
        var session = await AnonymousSessionAsync(factory);

        // Something only this user has, set before the account existed.
        var anonymousClient = SignedIn(factory, session.SessionToken);
        (await anonymousClient.PatchAsJsonAsync("/profile/mode", new { mode = "parent" }))
            .EnsureSuccessStatusCode();

        await ClaimAsync(factory, session.SessionToken, username, Password);

        // A second device: a fresh client that only ever logs in.
        var login = await LoginAsync(factory, username, Password);
        var profile = await SignedIn(factory, login.SessionToken)
            .GetFromJsonAsync<ProfileResponse>("/profile");

        Assert.Equal(session.UserId, profile!.UserId);
        Assert.Equal("parent", profile.Mode);
    }

    // The heart of it: the three ways a login can fail must be one answer.
    [Fact]
    public async Task A_wrong_password_and_an_unknown_username_give_byte_for_byte_the_same_answer()
    {
        using var factory = CreateFactory();

        var username = UniqueUsername();
        var session = await AnonymousSessionAsync(factory);
        await ClaimAsync(factory, session.SessionToken, username, Password);

        var wrongPassword = await LoginRawAsync(factory, username, "not-the-right-password");
        var unknownUser = await LoginRawAsync(factory, UniqueUsername(), Password);

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownUser.StatusCode);

        Assert.Equal(
            await wrongPassword.Content.ReadAsStringAsync(),
            await unknownUser.Content.ReadAsStringAsync(),
            StringComparer.Ordinal);
    }

    // A username that could never exist must not be told apart from one that
    // merely does not: otherwise the shape of the namespace leaks.
    [Fact]
    public async Task A_username_that_breaks_the_policy_fails_exactly_like_an_unknown_one()
    {
        using var factory = CreateFactory();

        var impossible = await LoginRawAsync(factory, "not a legal username!", Password);
        var unknown = await LoginRawAsync(factory, UniqueUsername(), Password);

        Assert.Equal(HttpStatusCode.Unauthorized, impossible.StatusCode);

        Assert.Equal(
            await unknown.Content.ReadAsStringAsync(),
            await impossible.Content.ReadAsStringAsync(),
            StringComparer.Ordinal);
    }

    [Fact]
    public async Task A_password_that_breaks_the_policy_fails_like_a_wrong_one_rather_than_with_a_400()
    {
        using var factory = CreateFactory();

        var username = UniqueUsername();
        var session = await AnonymousSessionAsync(factory);
        await ClaimAsync(factory, session.SessionToken, username, Password);

        var tooShort = await LoginRawAsync(factory, username, "x");
        var wrong = await LoginRawAsync(factory, username, "not-the-right-password");

        Assert.Equal(HttpStatusCode.Unauthorized, tooShort.StatusCode);
        Assert.Equal(
            await wrong.Content.ReadAsStringAsync(),
            await tooShort.Content.ReadAsStringAsync(),
            StringComparer.Ordinal);
    }

    [Fact]
    public async Task An_empty_body_fails_like_a_wrong_password_rather_than_with_a_400()
    {
        using var factory = CreateFactory();

        var response = await factory.CreateClient().PostAsync("/auth/login", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_login_failure_never_names_the_username_or_the_password()
    {
        using var factory = CreateFactory();

        const string attempted = "ivan-who-does-not-exist";
        const string guess = "a-guessed-password";

        var body = await (await LoginRawAsync(factory, attempted, guess)).Content.ReadAsStringAsync();

        Assert.DoesNotContain(attempted, body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(guess, body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_soft_deleted_account_cannot_be_logged_into_and_says_nothing_about_why()
    {
        using var factory = CreateFactory();

        var username = UniqueUsername();
        var session = await AnonymousSessionAsync(factory);
        await ClaimAsync(factory, session.SessionToken, username, Password);

        (await SignedIn(factory, session.SessionToken).DeleteAsync("/profile")).EnsureSuccessStatusCode();

        var deleted = await LoginRawAsync(factory, username, Password);
        var unknown = await LoginRawAsync(factory, UniqueUsername(), Password);

        Assert.Equal(HttpStatusCode.Unauthorized, deleted.StatusCode);
        Assert.Equal(
            await unknown.Content.ReadAsStringAsync(),
            await deleted.Content.ReadAsStringAsync(),
            StringComparer.Ordinal);
    }

    // --- lockout, through the endpoint -------------------------------------------

    [Fact]
    public async Task Repeated_wrong_passwords_lock_the_account_and_the_right_one_then_fails_too()
    {
        using var factory = CreateFactory(lockoutAfterFailures: 3);

        var username = UniqueUsername();
        var session = await AnonymousSessionAsync(factory);
        await ClaimAsync(factory, session.SessionToken, username, Password);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            Assert.Equal(
                HttpStatusCode.Unauthorized,
                (await LoginRawAsync(factory, username, "wrong-password-here")).StatusCode);
        }

        var locked = await LoginRawAsync(factory, username, Password);
        var wrong = await LoginRawAsync(factory, username, "wrong-password-here");

        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);

        // A lockout is indistinguishable from a wrong password.
        Assert.Equal(
            await wrong.Content.ReadAsStringAsync(),
            await locked.Content.ReadAsStringAsync(),
            StringComparer.Ordinal);
    }

    // The lockout window is a minute at its shortest, so it is driven rather
    // than waited out: the whole app runs on this clock for the test.
    [Fact]
    public async Task The_lockout_lifts_and_the_right_password_works_again()
    {
        var clock = new AdjustableTimeProvider(DateTimeOffset.UtcNow);

        using var factory = CreateFactory(lockoutAfterFailures: 2, clock: clock);

        var username = UniqueUsername();
        var session = await AnonymousSessionAsync(factory);
        await ClaimAsync(factory, session.SessionToken, username, Password);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            await LoginRawAsync(factory, username, "wrong-password-here");
        }

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await LoginRawAsync(factory, username, Password)).StatusCode);

        // Past the first lockout (one minute by default).
        clock.Advance(TimeSpan.FromMinutes(2));

        Assert.Equal(HttpStatusCode.OK, (await LoginRawAsync(factory, username, Password)).StatusCode);
    }

    // The three failures share a body and a status; this is the third thing
    // that would tell them apart. A locked-out account does the same hashing
    // work as a wrong password rather than returning the moment it is checked.
    [Fact]
    public async Task A_lockout_does_the_same_work_as_a_wrong_password_so_it_is_not_faster()
    {
        // High enough that one verification is measurable above the noise.
        using var factory = CreateFactory(lockoutAfterFailures: 2, iterations: 200_000);

        var username = UniqueUsername();
        var session = await AnonymousSessionAsync(factory);
        await ClaimAsync(factory, session.SessionToken, username, Password);

        var wrongPassword = await TimeAsync(() => LoginRawAsync(factory, username, "wrong-password-here"));

        // The second failure locks the account; from here on it is locked.
        await LoginRawAsync(factory, username, "wrong-password-here");

        var lockedOut = await TimeAsync(() => LoginRawAsync(factory, username, Password));

        // Not an equality claim -- a shared CI box makes that flaky. What
        // matters is that the lockout is not the obvious outlier it would be if
        // it skipped the hash: an untimed return lands near zero, while a
        // verification at 200k iterations takes tens of milliseconds.
        Assert.True(
            lockedOut > wrongPassword / 4,
            $"A lockout answered in {lockedOut.TotalMilliseconds:F0} ms against "
            + $"{wrongPassword.TotalMilliseconds:F0} ms for a wrong password, which is fast enough "
            + "to suggest it skipped the password verification.");
    }

    private static async Task<TimeSpan> TimeAsync(Func<Task<HttpResponseMessage>> request)
    {
        var started = System.Diagnostics.Stopwatch.StartNew();

        (await request()).Dispose();

        return started.Elapsed;
    }

    [Fact]
    public async Task One_account_being_locked_out_does_not_lock_another_one()
    {
        using var factory = CreateFactory(lockoutAfterFailures: 2);

        var locked = UniqueUsername();
        var untouched = UniqueUsername();

        foreach (var username in new[] { locked, untouched })
        {
            var session = await AnonymousSessionAsync(factory);
            await ClaimAsync(factory, session.SessionToken, username, Password);
        }

        for (var attempt = 0; attempt < 2; attempt++)
        {
            await LoginRawAsync(factory, locked, "wrong-password-here");
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginRawAsync(factory, locked, Password)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginRawAsync(factory, untouched, Password)).StatusCode);
    }

    // --- rate limiting -----------------------------------------------------------

    [Fact]
    public async Task Too_many_login_attempts_from_one_address_are_throttled()
    {
        using var factory = CreateFactory(loginPermitLimit: 3);
        var client = factory.CreateClient();

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var response = await client.PostAsJsonAsync(
                "/auth/login", Credentials(UniqueUsername(), Password));

            Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
        }

        var throttled = await client.PostAsJsonAsync("/auth/login", Credentials(UniqueUsername(), Password));

        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);

        var error = (await throttled.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error");
        Assert.Equal("rate_limited", error.GetProperty("code").GetString());
    }

    // The per-IP limit is useless against a botnet; this is the half that is
    // keyed on what the attacker cannot change.
    [Fact]
    public async Task Too_many_attempts_on_one_username_are_throttled_even_from_different_addresses()
    {
        using var factory = CreateFactory(
            attemptsPerUsername: 3, loginPermitLimit: 1000, forwardedHeaders: true);

        var username = UniqueUsername();

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var response = await LoginFromAsync(factory, $"203.0.113.{attempt + 1}", username, Password);

            Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
        }

        var throttled = await LoginFromAsync(factory, "203.0.113.200", username, Password);

        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
    }

    [Fact]
    public async Task The_per_username_limit_does_not_spill_onto_other_usernames()
    {
        using var factory = CreateFactory(attemptsPerUsername: 2, loginPermitLimit: 1000);

        var hammered = UniqueUsername();

        await LoginRawAsync(factory, hammered, Password);
        await LoginRawAsync(factory, hammered, Password);

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            (await LoginRawAsync(factory, hammered, Password)).StatusCode);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await LoginRawAsync(factory, UniqueUsername(), Password)).StatusCode);
    }

    [Fact]
    public async Task Too_many_claims_of_one_username_are_throttled_so_the_409_is_a_slow_oracle()
    {
        using var factory = CreateFactory(claimsPerUsername: 2, loginPermitLimit: 1000);

        var wanted = UniqueUsername();

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var session = await AnonymousSessionAsync(factory);
            var response = await ClaimRawAsync(factory, session.SessionToken, wanted, Password);

            Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
        }

        var last = await AnonymousSessionAsync(factory);
        var throttled = await ClaimRawAsync(factory, last.SessionToken, wanted, Password);

        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
    }

    // --- the anonymous flow is untouched -----------------------------------------

    [Fact]
    public async Task An_anonymous_session_still_works_exactly_as_before()
    {
        using var factory = CreateFactory();

        var created = await factory.CreateClient().PostAsync("/session", null);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var session = (await created.Content.ReadFromJsonAsync<SessionResponse>())!;

        await using var context = fixture.CreateContext();
        var user = await context.Users.SingleAsync(u => u.Id == Guid.Parse(session.UserId));

        Assert.Null(user.Username);
        Assert.Null(user.NormalizedUsername);
        Assert.Null(user.PasswordHash);
        Assert.Null(user.Mode);
        Assert.Equal(UserPreferences.Default, user.Preferences);

        // And it still reaches everything a session reaches.
        var profile = await SignedIn(factory, session.SessionToken)
            .GetFromJsonAsync<ProfileResponse>("/profile");

        Assert.Equal(session.UserId, profile!.UserId);
    }

    [Fact]
    public async Task Many_anonymous_users_coexist_with_no_usernames_and_no_unique_index_trouble()
    {
        using var factory = CreateFactory();

        var ids = new List<string>();

        for (var i = 0; i < 5; i++)
        {
            ids.Add((await AnonymousSessionAsync(factory)).UserId);
        }

        Assert.Equal(5, ids.Distinct(StringComparer.Ordinal).Count());
    }

    // --- helpers -----------------------------------------------------------------

    private static CredentialsRequest Credentials(string username, string password) =>
        new(username, password);

    private static string UniqueUsername() => "u" + Guid.NewGuid().ToString("N")[..12];

    private WardlineApiFactory CreateFactory(
        int? lockoutAfterFailures = null,
        TimeProvider? clock = null,
        int? iterations = null,
        int? loginPermitLimit = null,
        int? attemptsPerUsername = null,
        int? claimsPerUsername = null,
        bool forwardedHeaders = false)
    {
        var overrides = new Dictionary<string, string?>();

        if (lockoutAfterFailures is { } failures)
        {
            overrides["Accounts:LockoutAfterFailures"] = failures.ToString();
        }

        if (iterations is { } count)
        {
            overrides["Accounts:PasswordIterationCount"] = count.ToString();
        }

        if (loginPermitLimit is { } permits)
        {
            overrides["RateLimiting:LoginPermitLimit"] = permits.ToString();
            overrides["RateLimiting:LoginWindowSeconds"] = "60";
        }

        if (attemptsPerUsername is { } attempts)
        {
            overrides["Accounts:LoginAttemptsPerUsername"] = attempts.ToString();
        }

        if (claimsPerUsername is { } claims)
        {
            overrides["Accounts:ClaimAttemptsPerUsername"] = claims.ToString();
        }

        if (forwardedHeaders)
        {
            overrides["ForwardedHeaders:Enabled"] = "true";
        }

        return new WardlineApiFactory(
            connectionString: fixture.ConnectionString,
            configurationOverrides: overrides,
            timeProvider: clock);
    }

    private sealed class AdjustableTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }

    private static async Task<SessionResponse> AnonymousSessionAsync(WardlineApiFactory factory)
    {
        var response = await factory.CreateClient().PostAsync("/session", null);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<SessionResponse>())!;
    }

    private static HttpClient SignedIn(WardlineApiFactory factory, string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return client;
    }

    private static Task<HttpResponseMessage> ClaimRawAsync(
        WardlineApiFactory factory, string token, string username, string password) =>
        SignedIn(factory, token).PostAsJsonAsync("/account/claim", Credentials(username, password));

    private static async Task<AccountResponse> ClaimAsync(
        WardlineApiFactory factory, string token, string username, string password)
    {
        var response = await ClaimRawAsync(factory, token, username, password);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<AccountResponse>())!;
    }

    private static Task<HttpResponseMessage> LoginRawAsync(
        WardlineApiFactory factory, string username, string password) =>
        factory.CreateClient().PostAsJsonAsync("/auth/login", Credentials(username, password));

    private static async Task<SessionResponse> LoginAsync(
        WardlineApiFactory factory, string username, string password)
    {
        var response = await LoginRawAsync(factory, username, password);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<SessionResponse>())!;
    }

    private static async Task<HttpResponseMessage> LoginFromAsync(
        WardlineApiFactory factory, string address, string username, string password)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", address);

        return await client.PostAsJsonAsync("/auth/login", Credentials(username, password));
    }
}
