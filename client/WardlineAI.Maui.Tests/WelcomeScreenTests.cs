namespace WardlineAI.Maui.Tests;

// The first screen: three choices, none of them mandatory, shown once.
public class WelcomeScreenTests
{
    private const string Username = "ivan";
    private const string Password = "a-good-enough-password";

    // --- when the screen is shown ------------------------------------------------

    [Fact]
    public async Task A_fresh_install_lands_on_the_first_screen_not_on_mode_selection()
    {
        var harness = ClientHarness.Create();

        Assert.Equal($"//{AppRoutes.Welcome}", await harness.Launch().Router.ResolveStartRouteAsync());
    }

    [Fact]
    public async Task The_disclaimer_still_comes_before_it()
    {
        var harness = new ClientHarness(
            new FakeSessionApi(), new FakeSessionStore(), new FakeDisclaimerConsentStore(accepted: false));

        var services = harness.Launch();

        Assert.Equal($"//{AppRoutes.Disclaimer}", await services.Router.ResolveStartRouteAsync());

        harness.Disclaimer.MarkAccepted();

        Assert.Equal($"//{AppRoutes.Welcome}", await services.Router.ResolveAfterDisclaimerAsync());
    }

    // The whole point of gating it: a returning user goes straight in.
    [Theory]
    [InlineData(AppMode.Problem)]
    [InlineData(AppMode.Parent)]
    public async Task A_returning_user_never_sees_the_first_screen_again(AppMode mode)
    {
        var harness = ClientHarness.Create();

        var first = harness.Launch();
        await first.Router.ResolveStartRouteAsync();
        await first.Profile.SetModeAsync(mode);

        var second = await harness.Launch().Router.ResolveStartRouteAsync();
        var third = await harness.Launch().Router.ResolveStartRouteAsync();

        Assert.Equal(AppRoutes.AbsoluteFor(mode), second);
        Assert.Equal(AppRoutes.AbsoluteFor(mode), third);

        // The same anonymous session throughout: one user, created once.
        Assert.Equal(1, harness.Api.SessionsCreated);
    }

    // A stored mode that is no longer offered still means "been here before":
    // such a user picks again rather than being asked to register again.
    [Fact]
    public async Task A_mode_that_is_no_longer_offered_sends_the_user_to_pick_again_not_to_the_first_screen()
    {
        Assert.False(AppModes.IsSelectable(AppMode.Friend));

        var harness = ClientHarness.Create();

        var first = harness.Launch();
        await first.Router.ResolveStartRouteAsync();
        await first.Profile.SetModeAsync(AppMode.Friend);

        Assert.Equal($"//{AppRoutes.ModeSelection}", await harness.Launch().Router.ResolveStartRouteAsync());
    }

    [Fact]
    public void The_first_screen_is_a_declared_destination_and_not_a_tab_in_any_mode()
    {
        Assert.Contains(AppRoutes.Welcome, AppRoutes.Declared);
        Assert.DoesNotContain(AppRoutes.Welcome, AppRoutes.Detail);
        Assert.True(AppRoutes.IsKnown(AppRoutes.Welcome));

        Assert.All(
            AppModes.All.SelectMany(AppRoutes.TabsFor),
            screen => Assert.NotEqual(AppRoutes.Welcome, Screens.ToSlug(screen)));
    }

    // RouteRegistrar.EnsureShellDeclares throws at launch if a declared route
    // has no ShellContent, which is the one failure neither the build nor a
    // test of the catalog alone would catch.
    [Fact]
    public void Every_declared_route_has_a_shell_content_of_its_own()
    {
        var shell = Xaml("AppShell.xaml");

        Assert.All(
            AppRoutes.Declared,
            route => Assert.Contains($"Route=\"{route}\"", shell, StringComparison.Ordinal));
    }

    [Fact]
    public void The_first_screen_is_declared_before_mode_selection_in_the_shell()
    {
        var shell = Xaml("AppShell.xaml");

        Assert.True(
            shell.IndexOf($"Route=\"{AppRoutes.Welcome}\"", StringComparison.Ordinal)
            < shell.IndexOf($"Route=\"{AppRoutes.ModeSelection}\"", StringComparison.Ordinal));
    }

    // --- "Създай акаунт" ---------------------------------------------------------

    [Fact]
    public void Creating_an_account_opens_the_same_claim_form_settings_opens()
    {
        var route = ClientHarness.Create().Launch().Welcome.CreateAccountRoute;

        Assert.Equal(AppRoutes.SaveAccount, AppRoutes.Normalise(route));
        Assert.True(AppRoutes.IsKnown(route));

        // Told that it is a step on the way in, so it offers the way on.
        Assert.Contains(AppRoutes.OnTheWayIn, route, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Saving_an_account_from_the_first_screen_keeps_the_session_and_continues_to_mode_selection()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        var anonymous = await services.Session.InitializeAsync();

        var result = await services.Accounts.ClaimAsync(Username, Password, Password);

        Assert.True(result.Succeeded);

        // The claim attaches credentials to the session that already existed.
        Assert.Equal(anonymous, await harness.Store.ReadAsync());
        Assert.Equal(1, harness.Api.SessionsCreated);

        Assert.Equal($"//{AppRoutes.ModeSelection}", await services.Router.ResolveAfterWelcomeAsync());
    }

    // --- "Вход" ------------------------------------------------------------------

    [Fact]
    public void Logging_in_opens_the_login_screen_that_already_existed()
    {
        Assert.Equal(AppRoutes.Login, ClientHarness.Create().Launch().Welcome.LoginRoute);
    }

    [Fact]
    public async Task A_login_loads_the_accounts_own_data_and_goes_to_its_dashboard()
    {
        var harness = ClientHarness.Create();

        var accountUserId = harness.Api.GivenAccount(Username, Password);
        harness.Api.GivenMode(accountUserId, AppModes.Parent);

        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        var outcome = await services.Login.SubmitAsync(Username, Password);

        Assert.Null(outcome.Error);
        Assert.Equal(AppRoutes.AbsoluteFor(AppMode.Parent), outcome.Route);
        Assert.Equal(accountUserId, services.Session.UserId);
    }

    [Fact]
    public async Task An_account_with_no_mode_yet_is_the_only_one_sent_to_mode_selection()
    {
        var harness = ClientHarness.Create();

        harness.Api.GivenAccount(Username, Password);

        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        var outcome = await services.Login.SubmitAsync(Username, Password);

        Assert.Equal($"//{AppRoutes.ModeSelection}", outcome.Route);
    }

    // Never back to the screen it was opened from: that would be a loop.
    [Fact]
    public async Task A_successful_login_never_lands_back_on_the_first_screen()
    {
        var harness = ClientHarness.Create();

        harness.Api.GivenAccount(Username, Password);

        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        var outcome = await services.Login.SubmitAsync(Username, Password);

        Assert.NotEqual($"//{AppRoutes.Welcome}", outcome.Route);
    }

    [Fact]
    public async Task A_failed_login_shows_the_generic_message_and_stays_on_the_page()
    {
        var harness = ClientHarness.Create();

        harness.Api.GivenAccount(Username, Password);

        var services = harness.Launch();
        var anonymous = await services.Session.InitializeAsync();

        var outcome = await services.Login.SubmitAsync(Username, "not-the-password");

        Assert.Null(outcome.Route);
        Assert.Equal(AccountLabels.LoginFailed, outcome.Error);

        // And the session they arrived with is untouched.
        Assert.Equal(anonymous, await harness.Store.ReadAsync());
        Assert.Equal(anonymous.UserId, services.Session.UserId);
    }

    [Theory]
    [InlineData("nobody-at-all", Password)]
    [InlineData("not a legal name!", Password)]
    [InlineData("", Password)]
    [InlineData(Username, "")]
    public async Task Every_way_a_login_can_fail_keeps_the_user_on_the_page_with_one_message(
        string username, string password)
    {
        var harness = ClientHarness.Create();

        harness.Api.GivenAccount(Username, Password);

        var services = harness.Launch();
        await services.Session.InitializeAsync();

        var outcome = await services.Login.SubmitAsync(username, password);

        Assert.Null(outcome.Route);
        Assert.Equal(AccountLabels.LoginFailed, outcome.Error);
    }

    [Fact]
    public async Task A_login_that_cannot_reach_the_api_stays_on_the_page_too()
    {
        var harness = ClientHarness.Create();
        harness.Api.AccountsOffline = true;

        var services = harness.Launch();

        var outcome = await services.Login.SubmitAsync(Username, Password);

        Assert.Null(outcome.Route);
        Assert.Equal(AccountLabels.ConnectionFailed, outcome.Error);
    }

    // --- "Продължи анонимно" -----------------------------------------------------

    [Fact]
    public async Task Continuing_anonymously_is_todays_flow_with_nothing_added()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        var anonymous = await services.Session.InitializeAsync();

        var route = await services.Welcome.ContinueAnonymouslyAsync();

        Assert.Equal($"//{AppRoutes.ModeSelection}", route);

        // No new user, no new token, nothing claimed.
        Assert.Equal(1, harness.Api.SessionsCreated);
        Assert.Equal(anonymous, await harness.Store.ReadAsync());
        Assert.Equal(0, harness.Api.ClaimAttempts);
        Assert.Equal(0, harness.Api.LoginAttempts);
    }

    [Fact]
    public async Task Continuing_anonymously_with_a_mode_already_chosen_goes_to_that_dashboard()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();
        await services.Profile.SetModeAsync(AppMode.Problem);

        Assert.Equal(
            AppRoutes.AbsoluteFor(AppMode.Problem), await services.Welcome.ContinueAnonymouslyAsync());
    }

    // --- the copy ----------------------------------------------------------------

    [Theory]
    [InlineData(WelcomeLabels.CreateAccount, "Създай акаунт")]
    [InlineData(AccountLabels.LoginTitle, "Вход")]
    [InlineData(WelcomeLabels.ContinueAnonymously, "Продължи анонимно")]
    public void The_three_choices_are_worded_as_the_brief_asks(string actual, string expected)
    {
        Assert.Equal(expected, actual, StringComparer.Ordinal);
    }

    [Fact]
    public void Every_line_on_the_first_screen_is_bulgarian()
    {
        Assert.All(Copy, label => Assert.Contains(label, c => c is >= 'Ѐ' and <= 'ӿ'));
    }

    [Fact]
    public void Nothing_on_the_first_screen_says_an_account_is_required()
    {
        string[] forbidden = ["задължителен акаунт", "трябва да се регистрираш", "регистрацията е задължителна"];

        Assert.All(Copy, label => Assert.DoesNotContain(label, forbidden, StringComparer.OrdinalIgnoreCase));
    }

    // --- the markup --------------------------------------------------------------

    [Fact]
    public void The_first_screen_offers_exactly_the_three_choices_in_the_order_the_brief_gives()
    {
        var xaml = Xaml("WelcomePage.xaml");

        var create = xaml.IndexOf("WelcomeLabels.CreateAccount}", StringComparison.Ordinal);
        var login = xaml.IndexOf("AccountLabels.LoginTitle}", StringComparison.Ordinal);
        var anonymous = xaml.IndexOf("WelcomeLabels.ContinueAnonymously}", StringComparison.Ordinal);

        Assert.True(create >= 0, "WelcomePage.xaml does not offer the claim form.");
        Assert.True(login >= 0, "WelcomePage.xaml does not offer the login screen.");
        Assert.True(anonymous >= 0, "WelcomePage.xaml does not offer the anonymous path.");

        Assert.True(create < login && login < anonymous);

        Assert.Contains("Clicked=\"OnCreateAccountClicked\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Clicked=\"OnLoginClicked\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Clicked=\"OnContinueClicked\"", xaml, StringComparison.Ordinal);
    }

    // The anonymous path is the one with no secondary style on it, so it is the
    // only one drawn as the primary button: an account is offered, not required.
    [Fact]
    public void The_anonymous_path_is_the_only_one_drawn_as_the_default_button()
    {
        var buttons = Buttons(Xaml("WelcomePage.xaml"));

        Assert.Equal(3, buttons.Count);

        Assert.Contains("SecondaryButton", buttons["CreateAccountButton"], StringComparison.Ordinal);
        Assert.Contains("SecondaryButton", buttons["LoginButton"], StringComparison.Ordinal);
        Assert.DoesNotContain("SecondaryButton", buttons["ContinueButton"], StringComparison.Ordinal);
    }

    [Fact]
    public void The_first_screen_still_says_no_name_or_phone_is_needed()
    {
        Assert.Contains("WelcomeLabels.Anonymity}", Xaml("WelcomePage.xaml"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_first_screen_asks_for_nothing_of_its_own()
    {
        var xaml = Xaml("WelcomePage.xaml");

        Assert.DoesNotContain("IsPassword", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("<controls:BorderlessEntry", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void The_lines_are_bound_rather_than_typed_into_the_markup()
    {
        var xaml = Xaml("WelcomePage.xaml");

        Assert.All(Copy, label => Assert.DoesNotContain(label, xaml, StringComparison.Ordinal));
    }

    // The claim form's way on, which only the first screen's copy of it shows.
    [Fact]
    public void The_claim_form_has_a_way_on_that_is_hidden_until_it_is_earned()
    {
        var button = Buttons(Xaml("SaveAccountPage.xaml"))["ContinueButton"];

        Assert.Contains("IsVisible=\"False\"", button, StringComparison.Ordinal);
        Assert.Contains("WelcomeLabels.ContinueIntoTheApp}", button, StringComparison.Ordinal);
        Assert.Contains("Clicked=\"OnContinueClicked\"", button, StringComparison.Ordinal);
    }

    private static string[] Copy =>
    [
        WelcomeLabels.Welcome,
        WelcomeLabels.Tagline,
        WelcomeLabels.Anonymity,
        WelcomeLabels.ChooseHowHeading,
        WelcomeLabels.CreateAccount,
        WelcomeLabels.CreateAccountDescription,
        WelcomeLabels.LoginDescription,
        WelcomeLabels.ContinueAnonymously,
        WelcomeLabels.ContinueAnonymouslyDescription,
        WelcomeLabels.ContinueIntoTheApp,
    ];

    // One chunk per <Button>, keyed by x:Name, so a button's attributes are not
    // read off its neighbour.
    internal static Dictionary<string, string> Buttons(string xaml) =>
        xaml.Split("<Button ")
            .Skip(1)
            .Select(chunk => chunk[..chunk.IndexOf("/>", StringComparison.Ordinal)])
            .ToDictionary(
                chunk => chunk.Split("x:Name=\"")[1].Split('"')[0],
                chunk => chunk,
                StringComparer.Ordinal);

    internal static string Xaml(string name)
    {
        var path = Path.Combine(AppContext.BaseDirectory, name);

        Assert.True(File.Exists(path), $"{name} was not copied to {path}.");

        return File.ReadAllText(path);
    }
}
