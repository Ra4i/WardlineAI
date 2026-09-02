using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Controls;

// The one card component, used by all three dashboards and by nothing else.
// It draws a DashboardCard and has no opinion about what is in it: the four
// states come from the card, so a later task turning a placeholder into real
// data changes no code here.
//
// Built in code rather than XAML for the same reason PlaceholderPage is — it is
// one small layout, and a BindableProperty-and-triggers version of this would be
// more machinery than the whole dashboard currently contains.
public sealed class DashboardCardView : Border
{
    public DashboardCardView(DashboardCard card, Func<DashboardCard, Task> onAction)
    {
        Padding = 16;
        StrokeThickness = 1;

        // Semi-transparent grey rather than a theme colour: the app has no dark
        // palette yet, and this reads as an edge on either background.
        Stroke = Color.FromArgb("#40808080");
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 };

        var body = new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                new Label
                {
                    Text = card.Title,
                    FontSize = 16,
                    FontAttributes = FontAttributes.Bold,
                },
            },
        };

        // A spinner, never a placeholder number: a card showing "0" while it
        // loads is a card that lied for as long as the request took.
        if (card.State is CardState.Loading)
        {
            body.Add(new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Start });
        }
        else if (card.Value is { } value)
        {
            body.Add(new Label
            {
                Text = value,
                FontSize = 14,

                // Loaded data reads as data; a placeholder or an error reads as
                // neither, so nobody mistakes one for a measurement.
                FontAttributes = card.State is CardState.Loaded ? FontAttributes.None : FontAttributes.Italic,
                Opacity = card.State is CardState.Loaded ? 1 : 0.7,
            });
        }

        // In an error state the action is the retry. Every other state keeps the
        // card's own action, which is why a failed load leaves the quick links
        // — including SOS — working.
        var action = new Button
        {
            Text = card.CanRetry ? DashboardCard.RetryLabel : card.ActionLabel,
            AutomationId = $"{card.Title}:{(card.CanRetry ? "retry" : "action")}",
            HorizontalOptions = LayoutOptions.Start,
        };

        action.Clicked += (_, _) => _ = onAction(card);
        body.Add(action);

        Content = body;
    }
}
