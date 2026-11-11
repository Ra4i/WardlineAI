namespace WardlineAI.Maui.Tests;

public class AccountServiceTests
{
    private const string Username = "ivan";
    private const string Password = "a-good-enough-password";

    // --- claiming ----------------------------------------------------------------

    [Fact]
    public async Task Claiming_a_username_succeeds_and_reports_it_back()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();

        var result = await services.Accounts.ClaimAsync(Username, Password, Password);

        Assert.True(result.Succeeded);
        Assert.Equal(Username, result.Username);
        Assert.Null(result.Error);
    }

    [Fact]
    public async Task Claiming_does_not_change_the_stored_session()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        var before = await services.Session.InitializeAsync();

        await services.Accounts.ClaimAsync(Username, Password, Password);

        Assert.Equal(before, await harness.Store.ReadAsync());
        Assert.Equal(before.UserId, services.Session.UserId);
    }

    [Fact]
    public async Task A_username_somebody_else_has_is_reported_as_taken()
    {
        var harness = ClientHarness.Create();

        harness.Api.GivenAccount(Username, "somebody-elses-password");

        var services = harness.Launch();
        await services.Session.InitializeAsync();

        var result = await services.Accounts.ClaimAsync(Username, Password, Password);

        Assert.False(result.Succeeded);
        Assert.Equal(AccountOutcome.UsernameTaken, result.Outcome);
        Assert.Contains("заето", result.Error!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Claiming_twice_is_refused_and_says_credentials_cannot_be_changed()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();
        await services.Accounts.ClaimAsync(Username, Password, Password);

        var again = await services.Accounts.ClaimAsync("petar", "another-password", "another-password");

        Assert.False(again.Succeeded);
        Assert.Contains("вече", again.Error!, StringComparison.Ordinal);
    }

    // The confirmation field exists because there is no password reset: a typo
    // in the one password somebody has is worth catching before it is stored.
    [Fact]
    public async Task Two_passwords_that_do_not_match_never_reach_the_api()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();

        var result = await services.Accounts.ClaimAsync(Username, Password, Password + "typo");

        Assert.False(result.Succeeded);
        Assert.Equal(AccountLabels.PasswordsDoNotMatch, result.Error);
        Assert.Equal(0, harness.Api.ClaimAttempts);
    }

    [Fact]
    public async Task A_claim_with_no_confirmation_field_is_allowed_through()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();

        // passwordAgain: null is "this caller has no second field", not "empty".
        var result = await services.Accounts.ClaimAsync(Username, Password, null);

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData("ab", "a-good-enough-password", AccountLabels.UsernameLength)]
    [InlineData("", "a-good-enough-password", AccountLabels.UsernameRequired)]
    [InlineData("ivan petrov", "a-good-enough-password", AccountLabels.UsernameCharacters)]
    [InlineData("ivan@example.com", "a-good-enough-password", AccountLabels.UsernameCharacters)]
    [InlineData("...", "a-good-enough-password", AccountLabels.UsernameNeedsLetterOrDigit)]
    [InlineData("ivan", "short", AccountLabels.PasswordTooShort)]
    [InlineData("ivan", "", AccountLabels.PasswordRequired)]
    public async Task A_form_that_breaks_the_policy_is_refused_locally_without_a_round_trip(
        string username, string password, string expected)
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();

        var result = await services.Accounts.ClaimAsync(username, password, password);

        Assert.Equal(AccountOutcome.Invalid, result.Outcome);
        Assert.Equal(expected, result.Error);
        Assert.Equal(0, harness.Api.ClaimAttempts);
    }

    [Fact]
    public async Task A_cyrillic_username_is_accepted_by_the_client_side_check()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();

        var result = await services.Accounts.ClaimAsync("Иван", Password, Password);

        Assert.True(result.Succeeded);
        Assert.Equal("Иван", result.Username);
    }

    [Fact]
    public async Task Surrounding_whitespace_is_trimmed_before_the_username_is_sent()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        var session = await services.Session.InitializeAsync();
        await services.Accounts.ClaimAsync($"  {Username}  ", Password, Password);

        Assert.Equal(Username, harness.Api.UsernameOf(session.UserId));
    }

    [Fact]
    public async Task A_throttled_claim_says_so_rather_than_blaming_the_username()
    {
        var harness = ClientHarness.Create();
        harness.Api.ThrottleClaim = true;

        var services = harness.Launch();
        await services.Session.InitializeAsync();

        var result = await services.Accounts.ClaimAsync(Username, Password, Password);

        Assert.Equal(AccountOutcome.TooManyAttempts, result.Outcome);
        Assert.Equal(AccountLabels.TooManyAttempts, result.Error);
    }

    [Fact]
    public async Task A_claim_that_cannot_reach_the_api_reports_a_connection_problem()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();

        harness.Api.AccountsOffline = true;

        var result = await services.Accounts.ClaimAsync(Username, Password, Password);

        Assert.Equal(AccountOutcome.Unreachable, result.Outcome);
        Assert.Equal(AccountLabels.ConnectionFailed, result.Error);
    }

    // --- logging in --------------------------------------------------------------

    [Fact]
    public async Task Logging_in_replaces_the_stored_token_with_one_for_that_account()
    {
        var harness = ClientHarness.Create();

        var accountUserId = harness.Api.GivenAccount(Username, Password);

        var services = harness.Launch();

        // Arrives as an anonymous user, as every launch does.
        var anonymous = await services.Session.InitializeAsync();
        Assert.NotEqual(accountUserId, anonymous.UserId);

        var result = await services.Accounts.LoginAsync(Username, Password);

        Assert.True(result.Succeeded);

        var stored = await harness.Store.ReadAsync();
        Assert.NotNull(stored);
        Assert.Equal(accountUserId, stored.UserId);
        Assert.NotEqual(anonymous.Token, stored.Token);
        Assert.Equal(accountUserId, services.Session.UserId);
    }

    [Fact]
    public async Task After_logging_in_the_next_request_goes_out_as_the_account()
    {
        var harness = ClientHarness.Create();

        var accountUserId = harness.Api.GivenAccount(Username, Password);
        harness.Api.GivenMode(accountUserId, AppModes.Parent);

        var services = harness.Launch();
        await services.Session.InitializeAsync();

        await services.Accounts.LoginAsync(Username, Password);

        // The account's own data, not this device's.
        Assert.Equal(AppMode.Parent, await services.Profile.GetModeAsync());
    }

    [Fact]
    public async Task Logging_in_sends_the_user_to_the_route_the_accounts_mode_asks_for()
    {
        var harness = ClientHarness.Create();

        var accountUserId = harness.Api.GivenAccount(Username, Password);
        harness.Api.GivenMode(accountUserId, AppModes.Parent);

        var services = harness.Launch();
        await services.Session.InitializeAsync();

        await services.Accounts.LoginAsync(Username, Password);

        Assert.Equal(AppRoutes.AbsoluteFor(AppMode.Parent), await services.Router.ResolveAfterDisclaimerAsync());
    }

    [Fact]
    public async Task An_account_with_no_mode_yet_goes_to_mode_selection_rather_than_nowhere()
    {
        var harness = ClientHarness.Create();

        harness.Api.GivenAccount(Username, Password);

        var services = harness.Launch();
        await services.Session.InitializeAsync();

        await services.Accounts.LoginAsync(Username, Password);

        // ResolveAfterWelcomeAsync, as the login screen itself calls: an
        // account with no mode picks one rather than being sent back to the
        // first screen it just logged in from.
        Assert.Equal($"//{AppRoutes.ModeSelection}", await services.Router.ResolveAfterWelcomeAsync());
    }

    [Fact]
    public async Task Case_and_padding_in_the_typed_username_still_find_the_account()
    {
        var harness = ClientHarness.Create();

        var accountUserId = harness.Api.GivenAccount("Ivan", Password);

        var services = harness.Launch();
        await services.Session.InitializeAsync();

        var result = await services.Accounts.LoginAsync("  IVAN  ", Password);

        Assert.True(result.Succeeded);
        Assert.Equal(accountUserId, services.Session.UserId);
    }

    // --- failed logins -----------------------------------------------------------

    [Fact]
    public async Task A_wrong_password_and_an_unknown_username_give_the_same_message()
    {
        var harness = ClientHarness.Create();

        harness.Api.GivenAccount(Username, Password);

        var services = harness.Launch();
        await services.Session.InitializeAsync();

        var wrongPassword = await services.Accounts.LoginAsync(Username, "not-the-password");
        var unknownUser = await services.Accounts.LoginAsync("nobody-at-all", Password);

        Assert.Equal(AccountOutcome.LoginRejected, wrongPassword.Outcome);
        Assert.Equal(AccountOutcome.LoginRejected, unknownUser.Outcome);
        Assert.Equal(wrongPassword.Error, unknownUser.Error);
        Assert.Equal(AccountLabels.LoginFailed, wrongPassword.Error);
    }

    // The screen must not be a better oracle than the API: an impossible
    // username has to come back with the same answer as an unknown one.
    [Fact]
    public async Task An_impossible_username_fails_like_an_unknown_one_not_like_a_bad_form()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();

        var impossible = await services.Accounts.LoginAsync("not a legal name!", Password);
        var unknown = await services.Accounts.LoginAsync("nobody-at-all", Password);

        Assert.Equal(AccountOutcome.LoginRejected, impossible.Outcome);
        Assert.Equal(unknown.Error, impossible.Error);
    }

    [Fact]
    public async Task A_failed_login_leaves_the_anonymous_session_exactly_as_it_was()
    {
        var harness = ClientHarness.Create();

        harness.Api.GivenAccount(Username, Password);

        var services = harness.Launch();
        var anonymous = await services.Session.InitializeAsync();

        var clearsBefore = harness.Store.Clears;

        await services.Accounts.LoginAsync(Username, "not-the-password");

        Assert.Equal(anonymous, await harness.Store.ReadAsync());
        Assert.Equal(anonymous.UserId, services.Session.UserId);
        Assert.Equal(clearsBefore, harness.Store.Clears);
    }

    [Fact]
    public async Task An_empty_form_is_refused_with_the_generic_message_and_no_round_trip()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();

        foreach (var (username, password) in new[]
                 {
                     ((string?)null, (string?)Password),
                     ("", Password),
                     ("   ", Password),
                     (Username, null),
                     (Username, ""),
                 })
        {
            var result = await services.Accounts.LoginAsync(username, password);

            Assert.Equal(AccountOutcome.LoginRejected, result.Outcome);
            Assert.Equal(AccountLabels.LoginFailed, result.Error);
        }

        Assert.Equal(0, harness.Api.LoginAttempts);
    }

    [Fact]
    public async Task A_throttled_login_says_to_wait_rather_than_that_the_password_is_wrong()
    {
        var harness = ClientHarness.Create();
        harness.Api.ThrottleLogin = true;

        var services = harness.Launch();
        await services.Session.InitializeAsync();

        var result = await services.Accounts.LoginAsync(Username, Password);

        Assert.Equal(AccountOutcome.TooManyAttempts, result.Outcome);
        Assert.Equal(AccountLabels.TooManyAttempts, result.Error);
    }

    [Fact]
    public async Task A_login_that_cannot_reach_the_api_reports_a_connection_problem()
    {
        var harness = ClientHarness.Create();
        harness.Api.AccountsOffline = true;

        var services = harness.Launch();
        await services.Session.InitializeAsync();

        var result = await services.Accounts.LoginAsync(Username, Password);

        Assert.Equal(AccountOutcome.Unreachable, result.Outcome);
        Assert.Equal(AccountLabels.ConnectionFailed, result.Error);
    }

    // --- logging in does not mint an anonymous user on the way through -----------

    // POST /auth/login goes out on a client with no session handler, so a login
    // on a fresh install cannot quietly create an anonymous user first.
    [Fact]
    public async Task Logging_in_before_any_session_exists_creates_no_anonymous_user()
    {
        var harness = ClientHarness.Create();

        var accountUserId = harness.Api.GivenAccount(Username, Password);

        var services = harness.Launch();

        var result = await services.Accounts.LoginAsync(Username, Password);

        Assert.True(result.Succeeded);
        Assert.Equal(0, harness.Api.SessionsCreated);
        Assert.Equal(accountUserId, services.Session.UserId);
    }

    [Fact]
    public async Task A_failed_login_before_any_session_exists_creates_no_user_either()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Accounts.LoginAsync(Username, "not-the-password");

        Assert.Equal(0, harness.Api.SessionsCreated);
    }

    // --- reading the current account ---------------------------------------------

    [Fact]
    public async Task An_anonymous_user_reports_no_username()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        var session = await services.Session.InitializeAsync();

        var account = await services.Accounts.GetAsync();

        Assert.NotNull(account);
        Assert.Equal(session.UserId, account.UserId);
        Assert.Null(account.Username);
    }

    [Fact]
    public async Task A_claimed_user_reports_the_username_as_it_was_typed()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();
        await services.Accounts.ClaimAsync("Ivan", Password, Password);

        Assert.Equal("Ivan", (await services.Accounts.GetAsync())!.Username);
    }

    [Fact]
    public async Task An_unreachable_api_reports_nothing_rather_than_throwing()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();

        harness.Api.DiaryOffline = true;
        harness.Api.AccountsOffline = true;

        Assert.Null(await services.Accounts.GetAsync());
    }
}
