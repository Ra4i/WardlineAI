namespace WardlineAI.Maui.Pages;

// One type per screen, because Shell maps a route to a Type. They are grouped
// in one file precisely because there is nothing in them: fourteen near-empty
// files would suggest fourteen places worth looking.
//
// The tab screens are instantiated per mode through a ContentTemplate in
// AppShell.xaml. ChatPage and GuidancePage below render their own Bulgarian
// empty state from FriendChatPanel/GuidancePanel — the same arrangement
// GamificationPage uses — rather than PlaceholderPage's generic English
// dev text, since both are reachable screens a real user can land on.
// problem-chat and parent-chat moved to the real, DI-constructed
// WardlineAI.Maui.Pages.Chat pages in TASK-018 and TASK-020.

public sealed class ChatPage : ContentPage
{
    private readonly FriendChatPanel _panel = new();

    public ChatPage()
    {
        Title = FriendChatLabels.Title;

        Content = new VerticalStackLayout
        {
            // Clears the floating SOS button, which sits over the bottom
            // right of every screen — the same padding GamificationPage and
            // the real ChatPage reserve.
            Padding = new Thickness(16, 16, 16, 112),
            Spacing = 12,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label
                {
                    Text = FriendChatLabels.Title,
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

public sealed class GuidancePage : ContentPage
{
    private readonly GuidancePanel _panel = new();

    public GuidancePage()
    {
        Title = GuidanceLabels.Title;

        Content = new VerticalStackLayout
        {
            // Clears the floating SOS button, the same reasoning ChatPage
            // above follows.
            Padding = new Thickness(16, 16, 16, 112),
            Spacing = 12,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label
                {
                    Text = GuidanceLabels.Title,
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

public sealed class DiaryEntryPage : PlaceholderPage
{
    public DiaryEntryPage() : base("Запис в дневника", "TASK-014") { }
}

