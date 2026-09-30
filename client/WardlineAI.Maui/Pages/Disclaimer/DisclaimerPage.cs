namespace WardlineAI.Maui.Pages.Disclaimer;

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

        await AppNavigator.GoAsync(await router.ResolveAfterDisclaimerAsync());
    }
}
