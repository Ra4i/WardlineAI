using WardlineAI.Maui.Controls;

namespace WardlineAI.Maui.Pages.Safety;

public sealed class TrustedContactConsentPage : ContentPage
{
    public TrustedContactConsentPage(IConsentStore consent)
    {
        Title = SafetyLabels.ContactsTitle;
        Shell.SetNavBarIsVisible(this, true);

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(16, 16, 16, ScreenInsets.SosBottom),
                Spacing = 16,
                VerticalOptions = LayoutOptions.Center,
                Children =
                {
                    new Label
                    {
                        Text = SafetyLabels.ConsentTitle,
                        Style = AppResources.StyleOf("TitleLabel"),
                    },
                    Item(SafetyLabels.ConsentSendsNothingHeading, SafetyLabels.ConsentSendsNothingItem),
                    Item(SafetyLabels.ConsentYouChooseHeading, SafetyLabels.ConsentYouChooseItem),
                    Item(SafetyLabels.ConsentLocationHeading, SafetyLabels.ConsentLocationItem),
                    new Button
                    {
                        Text = SafetyLabels.ConsentAccept,
                        AutomationId = "trusted-contacts:consent-accept",
                        Margin = new Thickness(0, 8, 0, 0),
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
                        Style = AppResources.StyleOf("SecondaryButton"),
                        Command = new Command(async () => await AppNavigator.GoBackAsync()),
                    },
                },
            },
        };
    }

    private static Border Item(string heading, string text) =>
        new()
        {
            Style = AppResources.StyleOf("Card"),
            Padding = new Thickness(20, 16),
            Content = new VerticalStackLayout
            {
                Spacing = 6,
                Children =
                {
                    new Label { Text = heading, Style = AppResources.StyleOf("HeadingLabel") },
                    new Label { Text = text },
                },
            },
        };
}
