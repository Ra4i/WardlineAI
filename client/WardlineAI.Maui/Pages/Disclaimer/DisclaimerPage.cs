namespace WardlineAI.Maui.Pages.Disclaimer;

// Shown once, before anything else the app does — see StartupRouter, which
// is what sends someone here on every launch until they accept, the same
// once-then-never shape ModeSelectionPage follows for mode.
//
// One acceptance covers both statements below: WardlineAI is not a licensed
// provider, and — TASK-006a, added alongside that statement rather than in
// place of it — WardlineAI is a student project, not a commercial or
// clinically reviewed product. The same combined wording appears again,
// read-only, in Settings — see DisclaimerLabels and SettingsPage.xaml.
//
// Built in code rather than XAML, the same reasoning PrivacyPage and
// TrustedContactConsentPage give: nothing here changes state beyond the one
// button's own outcome, so bindings would be more machinery than the screen
// needs.
public sealed class DisclaimerPage : ContentPage
{
    public DisclaimerPage(IDisclaimerConsentStore consent, StartupRouter router)
    {
        Title = DisclaimerLabels.Title;
        Shell.SetNavBarIsVisible(this, false);
        Shell.SetTabBarIsVisible(this, false);

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(24),
                Spacing = 20,
                VerticalOptions = LayoutOptions.Center,
                Children =
                {
                    new Label
                    {
                        Text = DisclaimerLabels.Title,
                        FontSize = 22,
                        FontAttributes = FontAttributes.Bold,
                        HorizontalTextAlignment = TextAlignment.Center,
                    },
                    new Label
                    {
                        Text = DisclaimerLabels.NotLicensedProvider,
                        FontSize = 15,
                        HorizontalTextAlignment = TextAlignment.Center,
                    },
                    new Label
                    {
                        Text = DisclaimerLabels.StudentProject,
                        FontSize = 15,
                        HorizontalTextAlignment = TextAlignment.Center,
                    },
                    new Button
                    {
                        Text = DisclaimerLabels.Accept,
                        AutomationId = "disclaimer:accept",
                        Command = new Command(async () => await AcceptAsync(consent, router)),
                    },
                },
            },
        };
    }

    private static async Task AcceptAsync(IDisclaimerConsentStore consent, StartupRouter router)
    {
        consent.MarkAccepted();

        // The same resolver StartupPage trusts on every other launch, called
        // straight after acceptance rather than duplicating its mode check
        // here — see StartupRouter.ResolveAfterDisclaimerAsync.
        await AppNavigator.GoAsync(await router.ResolveAfterDisclaimerAsync());
    }
}
