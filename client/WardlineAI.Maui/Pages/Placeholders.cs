namespace WardlineAI.Maui.Pages;

public sealed class ChatPage : ContentPage
{
    private readonly FriendChatPanel _panel = new();

    public ChatPage()
    {
        Title = FriendChatLabels.Title;

        Content = new VerticalStackLayout
        {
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
