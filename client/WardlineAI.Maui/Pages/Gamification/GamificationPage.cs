namespace WardlineAI.Maui.Pages.Gamification;

// TASK-028's screen — still just the honest "nothing here yet" state
// GamificationPanel.Message holds, not the full badges-and-points screen the
// brief eventually asks for. Built from a ContentTemplate like every other
// still-unbuilt screen (see AppShell.xaml), so a parameterless constructor is
// all this needs; TASK-026's own data (GamificationService) already exists
// and already drives the dashboard's celebration, but nothing here reads it
// yet — see GamificationPanel's own header for what changes, and what does
// not, once something does.
public sealed class GamificationPage : ContentPage
{
    private readonly GamificationPanel _panel = new();

    public GamificationPage()
    {
        Title = GamificationLabels.Title;

        Content = new VerticalStackLayout
        {
            // Clears the floating SOS button, which sits over the bottom
            // right of every screen — the same padding ProgressPage and
            // ChatPage reserve.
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
