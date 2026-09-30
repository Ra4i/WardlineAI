
namespace WardlineAI.Maui.Controls;

public sealed class DashboardCardView : Border
{
    public DashboardCardView(DashboardCard card, Func<DashboardCard, Task> onAction)
    {
        Padding = 16;
        StrokeThickness = 1;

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

                FontAttributes = card.State is CardState.Loaded ? FontAttributes.None : FontAttributes.Italic,
                Opacity = card.State is CardState.Loaded ? 1 : 0.7,
            });
        }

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
