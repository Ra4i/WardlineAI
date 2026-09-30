namespace WardlineAI.Maui.Pages;
public abstract class PlaceholderPage : ContentPage
{
    protected PlaceholderPage(string title, string owner)
    {
        Title = title;

        Shell.SetNavBarIsVisible(this, true);

        Content = new VerticalStackLayout
        {
            Padding = 24,
            Spacing = 12,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label
                {
                    Text = title,
                    FontSize = 28,
                    HorizontalTextAlignment = TextAlignment.Center,
                },
                new Label
                {
                    Text = $"Placeholder — content arrives with {owner}.",
                    FontSize = 14,
                    HorizontalTextAlignment = TextAlignment.Center,
                },
            },
        };
    }
}
