namespace WardlineAI.Maui.Pages;
// Every screen the navigation skeleton routes to but that no task has filled in
// yet. Built in code rather than XAML because there is deliberately nothing to
// lay out: a title and the task that will replace it. Real content is out of
// scope for TASK-008, and a shared base is what keeps that honest — there is no
// page here quietly growing half a feature.
public abstract class PlaceholderPage : ContentPage
{
    protected PlaceholderPage(string title, string owner)
    {
        Title = title;

        // Pushed screens need the navigation bar for their back button; the
        // shell hides it only on the two pre-mode screens.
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
