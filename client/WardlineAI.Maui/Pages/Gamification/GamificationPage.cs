using WardlineAI.Maui.Controls;

namespace WardlineAI.Maui.Pages.Gamification;

public sealed class GamificationPage : ContentPage
{
    private readonly GamificationPanel _panel = new();

    public GamificationPage()
    {
        Title = GamificationLabels.Title;

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(16, 16, 16, ScreenInsets.SosBottom),
                Spacing = 12,
                Children =
                {
                    new Border
                    {
                        Style = AppResources.StyleOf("Card"),
                        Padding = new Thickness(16, 24),
                        Content = new Label
                        {
                            Text = _panel.Message,
                            HorizontalTextAlignment = TextAlignment.Center,
                            TextColor = AppResources.ColorOf("TextMuted"),
                        },
                    },
                },
            },
        };
    }
}
