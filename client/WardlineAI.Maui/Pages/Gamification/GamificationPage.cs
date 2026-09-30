namespace WardlineAI.Maui.Pages.Gamification;

public sealed class GamificationPage : ContentPage
{
    private readonly GamificationPanel _panel = new();

    public GamificationPage()
    {
        Title = GamificationLabels.Title;

        Content = new VerticalStackLayout
        {
            Padding = new Thickness(16, 16, 16, 112),
            Spacing = 12,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label
                {
                    Text = GamificationLabels.Title,
                    FontSize = 28,
                    HorizontalTextAlignment = TextAlignment.Center,
                },
                new Label
                {
                    Text = _panel.Message,
                    FontSize = 14,
                    Opacity = 0.7,
                    HorizontalTextAlignment = TextAlignment.Center,
                },
            },
        };
    }
}
