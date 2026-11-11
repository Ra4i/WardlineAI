namespace WardlineAI.Maui.Tests;

// "Изход" in Settings: offered only to somebody who has a way back in.
public class SignOutTests
{
    private const string Username = "ivan";
    private const string Password = "a-good-enough-password";

    // --- who is offered it -------------------------------------------------------

    // The rule that matters most here. An anonymous user's token is the only
    // key to their own data, so a way out would be a way to lose it.
    [Fact]
    public async Task An_anonymous_user_is_not_offered_a_way_out()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();

        var state = await services.AccountCard.ReadAsync();

        Assert.False(state.CanSignOut);
        Assert.True(state.CanSave);
        Assert.Equal(AccountLabels.SettingsEntryAnonymous, state.Caption);
    }

    [Fact]
    public async Task An_account_is_offered_one_and_is_not_asked_to_save_again()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();
        await services.Accounts.ClaimAsync(Username, Password, Password);

        var state = await services.AccountCard.ReadAsync();

        Assert.True(state.CanSignOut);
        Assert.False(state.CanSave);
        Assert.Equal(AccountLabels.SettingsEntryClaimed + Username, state.Caption);
    }

    [Fact]
    public async Task Logging_in_on_this_device_is_offered_one_too()
    {
        var harness = ClientHarness.Create();

        harness.Api.GivenAccount(Username, Password);

        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();
        await services.Login.SubmitAsync(Username, Password);

        Assert.True((await services.AccountCard.ReadAsync()).CanSignOut);
    }

    // An API that cannot be reached must not be guessed about in the direction
    // that loses data.
    [Fact]
    public async Task An_unreachable_api_is_treated_as_anonymous_rather_than_as_an_account()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();
        await services.Accounts.ClaimAsync(Username, Password, Password);

        harness.Api.AccountsOffline = true;

        var state = await services.AccountCard.ReadAsync();

        Assert.False(state.CanSignOut);
        Assert.Equal(AccountPanel.Anonymous, state);
    }

    // --- what it does ------------------------------------------------------------

    [Fact]
    public async Task Signing_out_clears_the_stored_token()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();
        await services.Accounts.ClaimAsync(Username, Password, Password);

        Assert.NotNull(await harness.Store.ReadAsync());

        await services.AccountCard.SignOutAsync();

        Assert.Null(await harness.Store.ReadAsync());
        Assert.Equal(1, harness.Store.Clears);
        Assert.Null(services.Session.UserId);
    }

    [Fact]
    public async Task Signing_out_returns_to_the_first_screen()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();
        await services.Accounts.ClaimAsync(Username, Password, Password);

        // Through startup, because a new anonymous session has to exist before
        // anything on the first screen can be done.
        Assert.Equal($"//{AppRoutes.Startup}", await services.AccountCard.SignOutAsync());

        Assert.Equal($"//{AppRoutes.Welcome}", await services.Router.ResolveStartRouteAsync());
    }

    [Fact]
    public async Task The_launch_after_signing_out_is_a_new_anonymous_user_not_the_old_account()
    {
        var harness = ClientHarness.Create();

        var services = harness.Launch();
        var account = await services.Session.InitializeAsync();
        await services.Accounts.ClaimAsync(Username, Password, Password);

        await services.AccountCard.SignOutAsync();

        var after = harness.Launch();
        await after.Router.ResolveStartRouteAsync();

        Assert.NotEqual(account.UserId, after.Session.UserId);
        Assert.Equal(2, harness.Api.SessionsCreated);
        Assert.False((await after.AccountCard.ReadAsync()).CanSignOut);
    }

    // The account's data is not deleted by signing out: the same credentials
    // bring it back.
    [Fact]
    public async Task Signing_out_and_back_in_returns_to_the_same_account()
    {
        var harness = ClientHarness.Create();

        var services = harness.Launch();
        var session = await services.Session.InitializeAsync();

        await services.Accounts.ClaimAsync(Username, Password, Password);
        await services.Profile.SetModeAsync(AppMode.Parent);

        await services.AccountCard.SignOutAsync();

        var after = harness.Launch();
        await after.Router.ResolveStartRouteAsync();

        var outcome = await after.Login.SubmitAsync(Username, Password);

        Assert.Equal(AppRoutes.AbsoluteFor(AppMode.Parent), outcome.Route);
        Assert.Equal(session.UserId, after.Session.UserId);
        Assert.Equal(Username, (await after.Accounts.GetAsync())!.Username);
    }

    // --- two accounts on one device ----------------------------------------------

    [Fact]
    public async Task Two_accounts_can_take_turns_on_one_device_without_mixing_their_data()
    {
        var harness = ClientHarness.Create();

        var ivan = harness.Api.GivenAccount(Username, Password);
        var petar = harness.Api.GivenAccount("petar", "another-good-password");

        harness.Api.GivenMode(ivan, AppModes.Parent);
        harness.Api.GivenMode(petar, AppModes.Problem);

        var first = harness.Launch();
        await first.Router.ResolveStartRouteAsync();

        Assert.Equal(AppRoutes.AbsoluteFor(AppMode.Parent), (await first.Login.SubmitAsync(Username, Password)).Route);
        Assert.Equal(ivan, first.Session.UserId);

        await first.AccountCard.SignOutAsync();

        var second = harness.Launch();
        await second.Router.ResolveStartRouteAsync();

        Assert.Equal(
            AppRoutes.AbsoluteFor(AppMode.Problem),
            (await second.Login.SubmitAsync("petar", "another-good-password")).Route);

        Assert.Equal(petar, second.Session.UserId);
        Assert.Equal("petar", (await second.Accounts.GetAsync())!.Username);
    }

    // --- the copy and the markup -------------------------------------------------

    [Theory]
    [InlineData(AccountLabels.SignOut, "Изход")]
    [InlineData(AccountLabels.SignOutCancel, "Отказ")]
    public void The_wording_is_the_bulgarian_the_brief_asks_for(string actual, string expected)
    {
        Assert.Equal(expected, actual, StringComparer.Ordinal);
    }

    // There is no password reset, so the confirmation has to say what comes
    // back and how, rather than only ask twice.
    [Fact]
    public void The_confirmation_says_the_data_stays_and_what_brings_it_back()
    {
        Assert.Contains("остават", AccountLabels.SignOutExplanation, StringComparison.Ordinal);
        Assert.Contains("потребителско име и парола", AccountLabels.SignOutExplanation, StringComparison.Ordinal);

        Assert.All(
            new[] { AccountLabels.SignOut, AccountLabels.SignOutTitle, AccountLabels.SignOutExplanation },
            label => Assert.Contains(label, c => c is >= 'Ѐ' and <= 'ӿ'));
    }

    [Fact]
    public void Nothing_in_the_confirmation_says_the_data_is_deleted()
    {
        foreach (var word in new[] { "изтрив", "изтрие", "губиш", "безвъзвратно" })
        {
            Assert.DoesNotContain(word, AccountLabels.SignOutExplanation, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Settings_hides_the_button_until_the_account_state_says_otherwise()
    {
        var button = WelcomeScreenTests.Buttons(WelcomeScreenTests.Xaml("SettingsPage.xaml"))["SignOutButton"];

        Assert.Contains("IsVisible=\"False\"", button, StringComparison.Ordinal);
        Assert.Contains("AccountLabels.SignOut}", button, StringComparison.Ordinal);
        Assert.Contains("Clicked=\"OnSignOutClicked\"", button, StringComparison.Ordinal);
    }

    [Fact]
    public void Settings_offers_it_after_the_save_account_button_not_instead_of_it()
    {
        var xaml = WelcomeScreenTests.Xaml("SettingsPage.xaml");

        var save = xaml.IndexOf("x:Name=\"SaveAccountButton\"", StringComparison.Ordinal);
        var signOut = xaml.IndexOf("x:Name=\"SignOutButton\"", StringComparison.Ordinal);

        Assert.True(save >= 0 && signOut > save);
    }
}
