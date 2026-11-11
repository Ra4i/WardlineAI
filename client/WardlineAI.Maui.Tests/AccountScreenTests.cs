namespace WardlineAI.Maui.Tests;

public class AccountScreenTests
{
    // --- the copy ----------------------------------------------------------------

    [Theory]
    [InlineData(AccountLabels.SaveTitle, "Запази акаунта")]
    [InlineData(AccountLabels.LoginTitle, "Вход")]
    [InlineData(AccountLabels.Login, "Влез")]
    [InlineData(AccountLabels.Username, "Потребителско име")]
    [InlineData(AccountLabels.Password, "Парола")]
    [InlineData(AccountLabels.PasswordAgain, "Повтори паролата")]
    [InlineData(AccountLabels.ContinueAnonymously, "Продължи без акаунт")]
    public void The_wording_the_brief_asks_for_is_the_wording_on_the_screen(string actual, string expected)
    {
        Assert.Equal(expected, actual, StringComparer.Ordinal);
    }

    [Fact]
    public void Every_label_is_bulgarian()
    {
        Assert.All(All, label => Assert.Contains(label, c => c is >= 'Ѐ' and <= 'ӿ'));
    }

    [Fact]
    public void No_label_is_left_in_english()
    {
        string[] english =
        [
            "Login", "Log in", "Sign in", "Sign up", "Register", "Save account", "Username", "Password",
            "Confirm password", "Continue without an account", "Forgot password",
        ];

        Assert.All(All, label => Assert.DoesNotContain(label, english, StringComparer.OrdinalIgnoreCase));
    }

    // The one thing this feature has to say out loud, because it cannot be
    // undone: there is no reset, and a forgotten password loses the account.
    [Fact]
    public void The_no_reset_warning_says_both_halves_plainly()
    {
        Assert.Contains("няма възстановяване на парола", AccountLabels.NoPasswordReset, StringComparison.Ordinal);
        Assert.Contains("губиш достъпа", AccountLabels.NoPasswordReset, StringComparison.Ordinal);
    }

    [Fact]
    public void Nothing_in_the_copy_promises_a_reset_or_asks_for_contact_details()
    {
        string[] forbidden = ["имейл адрес", "e-mail", "email", "телефонен номер", "SMS", "възстанови паролата"];

        foreach (var label in All)
        {
            foreach (var phrase in forbidden)
            {
                // The one exception: saying that no email is collected, which is
                // the reason there can be no reset.
                if (label == AccountLabels.NoPasswordReset || label == AccountLabels.SaveStillAnonymous)
                {
                    continue;
                }

                Assert.DoesNotContain(phrase, label, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    // Three ways to fail, one message, exactly as the API answers.
    [Fact]
    public void There_is_one_message_for_every_way_a_login_can_fail()
    {
        Assert.Contains("Грешно потребителско име или парола", AccountLabels.LoginFailed, StringComparison.Ordinal);

        // It must not name which of the two was wrong.
        Assert.DoesNotContain("не съществува", AccountLabels.LoginFailed, StringComparison.Ordinal);
        Assert.DoesNotContain("заключен", AccountLabels.LoginFailed, StringComparison.Ordinal);
        Assert.DoesNotContain("блокиран", AccountLabels.LoginFailed, StringComparison.Ordinal);
    }

    // The client's copy has to match what the API sends, since that is the
    // message a jury member will see if the API's wording ever wins.
    [Fact]
    public void The_login_failure_message_is_the_wording_the_api_uses()
    {
        // Kept in step by hand, and asserted here so a change on either side
        // fails rather than drifts. The API's constant is AccountService
        // .LoginFailedMessage, checked against this in the backend's
        // AccountPolicyDriftTests.
        Assert.Equal(
            "Грешно потребителско име или парола. Ако си опитвал няколко пъти, изчакай малко и опитай отново.",
            AccountLabels.LoginFailed,
            StringComparer.Ordinal);
    }

    [Fact]
    public void Each_failure_has_a_message_of_its_own()
    {
        string[] failures =
        [
            AccountLabels.LoginFailed,
            AccountLabels.UsernameTaken,
            AccountLabels.AlreadyHasAccount,
            AccountLabels.TooManyAttempts,
            AccountLabels.ConnectionFailed,
            AccountLabels.PasswordsDoNotMatch,
        ];

        Assert.Equal(failures.Length, failures.Distinct(StringComparer.Ordinal).Count());
        Assert.All(failures, message => Assert.Contains(message, c => c is >= 'Ѐ' and <= 'ӿ'));
    }

    // --- the claim screen's markup -----------------------------------------------

    [Fact]
    public void The_save_screen_warns_about_the_missing_reset_before_it_asks_for_a_password()
    {
        var xaml = Xaml("SaveAccountPage.xaml");

        var warning = xaml.IndexOf("AccountLabels.NoPasswordReset}", StringComparison.Ordinal);
        var password = xaml.IndexOf("AccountLabels.Password}", StringComparison.Ordinal);

        Assert.True(warning >= 0, "SaveAccountPage.xaml does not show the no-reset warning.");
        Assert.True(password >= 0, "SaveAccountPage.xaml has no password field.");
        Assert.True(warning < password, "The warning must come before the password field.");
    }

    [Fact]
    public void The_save_screen_asks_for_the_password_twice()
    {
        var xaml = Xaml("SaveAccountPage.xaml");

        Assert.Contains("AccountLabels.Password}", xaml, StringComparison.Ordinal);
        Assert.Contains("AccountLabels.PasswordAgain}", xaml, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("SaveAccountPage.xaml")]
    [InlineData("LoginPage.xaml")]
    public void Every_password_field_is_masked(string file)
    {
        var xaml = Xaml(file);

        // One chunk per named control, each ending where the next one starts,
        // so a field's attributes are not read off its neighbour.
        var fields = xaml.Split("x:Name=\"").Skip(1).ToList();

        Assert.NotEmpty(fields);

        var masked = 0;

        foreach (var field in fields)
        {
            var name = field[..field.IndexOf('"', StringComparison.Ordinal)];

            if (!name.Contains("Password", StringComparison.Ordinal))
            {
                continue;
            }

            Assert.Contains("IsPassword=\"True\"", field, StringComparison.Ordinal);
            masked++;
        }

        Assert.True(masked > 0, $"{file} has no password field to mask.");
    }

    [Theory]
    [InlineData("SaveAccountPage.xaml")]
    [InlineData("LoginPage.xaml")]
    [InlineData("ModeSelectionPage.xaml")]
    [InlineData("WelcomePage.xaml")]
    public void The_labels_are_bound_rather_than_typed_into_the_markup(string file)
    {
        var xaml = Xaml(file);

        Assert.All(All, label => Assert.DoesNotContain(label, xaml, StringComparison.Ordinal));
    }

    // --- the login screen's markup -----------------------------------------------

    // The whole point: somebody who has no account must be able to leave this
    // screen and carry on anonymously.
    [Fact]
    public void The_login_screen_offers_a_way_on_without_an_account()
    {
        var xaml = Xaml("LoginPage.xaml");

        Assert.Contains("AccountLabels.ContinueAnonymously}", xaml, StringComparison.Ordinal);
        Assert.Contains("Clicked=\"OnContinueClicked\"", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void The_login_screen_says_there_is_no_reset_too_so_nobody_looks_for_one()
    {
        Assert.Contains(
            "AccountLabels.NoPasswordReset}", Xaml("LoginPage.xaml"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_login_screen_has_no_forgotten_password_link()
    {
        var markup = WithoutComments(Xaml("LoginPage.xaml"));

        Assert.DoesNotContain("Forgot", markup, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("забравена", markup, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ForgotPassword", markup, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ResetPassword", markup, StringComparison.OrdinalIgnoreCase);
    }

    // The comments explain why something is absent, which means they contain
    // the words an absence test looks for.
    private static string WithoutComments(string xaml) =>
        System.Text.RegularExpressions.Regex.Replace(
            xaml, "<!--.*?-->", string.Empty, System.Text.RegularExpressions.RegexOptions.Singleline);

    // --- mode selection ----------------------------------------------------------

    // Login is offered on the first screen now (WelcomeScreenTests), and still
    // here as well, after the modes rather than instead of them: choosing a
    // mode is still the way in.
    [Fact]
    public void Mode_selection_still_offers_login_without_putting_it_before_the_modes()
    {
        var xaml = Xaml("ModeSelectionPage.xaml");

        var login = xaml.IndexOf("AccountLabels.LoginTitle}", StringComparison.Ordinal);
        var problem = xaml.IndexOf("ModeLabels.Problem}", StringComparison.Ordinal);
        var parent = xaml.IndexOf("ModeLabels.Parent}", StringComparison.Ordinal);

        Assert.True(login >= 0, "ModeSelectionPage.xaml does not offer a login entry.");
        Assert.True(problem >= 0 && parent >= 0);
        Assert.True(login > problem && login > parent, "Login must come after the mode cards.");

        Assert.Contains("Clicked=\"OnLoginClicked\"", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void Mode_selection_still_says_no_name_or_phone_is_needed()
    {
        // Adding a login entry must not quietly retract the anonymity promise.
        Assert.Contains(
            "WelcomeLabels.Anonymity}", Xaml("ModeSelectionPage.xaml"), StringComparison.Ordinal);
    }

    // --- Settings ----------------------------------------------------------------

    [Fact]
    public void Settings_offers_the_claim_flow_after_everything_that_is_not_optional()
    {
        var xaml = Xaml("SettingsPage.xaml");

        var save = xaml.IndexOf("AccountLabels.Save}", StringComparison.Ordinal);
        var appLock = xaml.IndexOf("SettingsLabels.AppLock}", StringComparison.Ordinal);

        Assert.True(save >= 0, "SettingsPage.xaml does not offer the save-account flow.");
        Assert.True(save > appLock, "The optional account card belongs after the settings themselves.");

        Assert.Contains("Clicked=\"OnSaveAccountClicked\"", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void Settings_says_which_of_the_two_this_device_is()
    {
        var xaml = Xaml("SettingsPage.xaml");

        Assert.Contains("AccountLabels.SettingsEntryAnonymous}", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"AccountStateLabel\"", xaml, StringComparison.Ordinal);
    }

    // --- routes ------------------------------------------------------------------

    [Fact]
    public void Both_screens_are_routes_the_app_can_reach()
    {
        Assert.Contains(AppRoutes.Login, AppRoutes.Detail);
        Assert.Contains(AppRoutes.SaveAccount, AppRoutes.Detail);

        Assert.True(AppRoutes.IsKnown(AppRoutes.Login));
        Assert.True(AppRoutes.IsKnown(AppRoutes.SaveAccount));
    }

    // Neither is a tab or a start destination: the route a new anonymous user
    // takes through the app is unchanged.
    [Fact]
    public void Neither_screen_is_on_the_path_a_new_anonymous_user_takes()
    {
        Assert.DoesNotContain(AppRoutes.Login, AppRoutes.Declared);
        Assert.DoesNotContain(AppRoutes.SaveAccount, AppRoutes.Declared);

        foreach (var mode in AppModes.All)
        {
            Assert.DoesNotContain(AppRoutes.Login, AppRoutes.TabsFor(mode).Select(Screens.ToSlug));
        }
    }

    private static string[] All =>
    [
        AccountLabels.SaveTitle,
        AccountLabels.SaveHeading,
        AccountLabels.SaveExplanation,
        AccountLabels.SaveStillAnonymous,
        AccountLabels.NoPasswordReset,
        AccountLabels.Username,
        AccountLabels.Password,
        AccountLabels.PasswordAgain,
        AccountLabels.UsernameHint,
        AccountLabels.PasswordHint,
        AccountLabels.Save,
        AccountLabels.Saved,
        AccountLabels.LoginTitle,
        AccountLabels.LoginHeading,
        AccountLabels.LoginExplanation,
        AccountLabels.Login,
        AccountLabels.ContinueAnonymously,
        AccountLabels.LoginFailed,
        AccountLabels.UsernameTaken,
        AccountLabels.AlreadyHasAccount,
        AccountLabels.TooManyAttempts,
        AccountLabels.ConnectionFailed,
        AccountLabels.PasswordsDoNotMatch,
        AccountLabels.SettingsEntryAnonymous,
        AccountLabels.SignOut,
        AccountLabels.SignOutTitle,
        AccountLabels.SignOutExplanation,
        AccountLabels.SignOutCancel,
    ];

    private static string Xaml(string name)
    {
        var path = Path.Combine(AppContext.BaseDirectory, name);

        Assert.True(File.Exists(path), $"{name} was not copied to {path}.");

        return File.ReadAllText(path);
    }
}
