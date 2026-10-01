namespace WardlineAI.Maui.Pages.Disclaimer;

public sealed class DisclaimerPage : ContentPage
{
    public DisclaimerPage(IDisclaimerConsentStore consent, StartupRouter router)
    {
        Title = DisclaimerLabels.Title;
        Shell.SetNavBarIsVisible(this, false);
        Shell.SetTabBarIsVisible(this, false);

        var heading = new Label
        {
            Text = DisclaimerLabels.Title,
            Style = AppStyle("TitleLabel"),
        };
        SemanticProperties.SetHeadingLevel(heading, SemanticHeadingLevel.Level1);

        // Bottom padding keeps the button clear of the floating SOS button.
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(24, 32, 24, 120),
                Spacing = 24,
                VerticalOptions = LayoutOptions.Center,
                Children =
                {
                    heading,
                    new Border
                    {
                        Style = AppStyle("Card"),
                        Content = new VerticalStackLayout
                        {
                            Spacing = 16,
                            Children =
                            {
                                new Label { Text = DisclaimerLabels.NotLicensedProvider },
                                new Label { Text = DisclaimerLabels.StudentProject },
                            },
                        },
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

    private static Style AppStyle(string key) => (Style)Application.Current!.Resources[key];

    private static async Task AcceptAsync(IDisclaimerConsentStore consent, StartupRouter router)
    {
        consent.MarkAccepted();

        await AppNavigator.GoAsync(await router.ResolveAfterDisclaimerAsync());
    }
}
