namespace WardlineAI.Maui.Pages.Safety;

public sealed class TrustedContactConsentPage : ContentPage
{
    public TrustedContactConsentPage(IConsentStore consent)
    {
        Title = SafetyLabels.ConsentTitle;
        Shell.SetNavBarIsVisible(this, true);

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
                        Text = SafetyLabels.ConsentTitle,
                        FontSize = 22,
                        FontAttributes = FontAttributes.Bold,
                        HorizontalTextAlignment = TextAlignment.Center,
                    },
                    new Label
                    {
                        Text = SafetyLabels.ConsentBody,
                        FontSize = 16,
                        HorizontalTextAlignment = TextAlignment.Center,
                    },
                    new Button
                    {
                        Text = SafetyLabels.ConsentAccept,
                        AutomationId = "trusted-contacts:consent-accept",
                        Command = new Command(async () =>
                        {
                            consent.MarkConsented();
                            await AppNavigator.GoBackAsync();
                        }),
                    },
                    new Button
                    {
                        Text = SafetyLabels.ConsentDecline,
                        AutomationId = "trusted-contacts:consent-decline",
                        Command = new Command(async () => await AppNavigator.GoBackAsync()),
                    },
                },
            },
        };
    }
}
