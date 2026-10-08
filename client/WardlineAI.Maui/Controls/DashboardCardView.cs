namespace WardlineAI.Maui.Controls;

// One card, three looks: a primary card that leads the page, a standard card
// (small caption, value, optional action) and a compact quick-link row.
public sealed class DashboardCardView : Border
{
    public DashboardCardView(DashboardCard card, Func<DashboardCard, Task> onAction, bool isPrimary = false)
    {
        Style = AppStyle("Card");

        var isLink = card.State is CardState.Loaded && card.Value is null;

        if (isLink && !isPrimary)
        {
            BuildLink(card, onAction);

            return;
        }

        Build(card, onAction, isPrimary, isLink);
    }

    private void Build(DashboardCard card, Func<DashboardCard, Task> onAction, bool isPrimary, bool isLink)
    {
        Padding = new Thickness(20, 16);

        if (isPrimary)
        {
            BackgroundColor = AppColor("PrimarySoft");
            Stroke = new SolidColorBrush(AppColor("Primary"));
        }

        var body = new VerticalStackLayout { Spacing = 8 };

        if (isLink)
        {
            body.Add(new Label { Text = card.Title, Style = AppStyle("TitleLabel") });
        }
        else
        {
            body.Add(new Label { Text = card.Title, Style = AppStyle("CaptionLabel") });

            if (card.State is CardState.Loading)
            {
                body.Add(new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Start });
            }
            else if (card.Value is { } value)
            {
                body.Add(card.State is CardState.Loaded
                    ? new Label { Text = value, Style = AppStyle(isPrimary ? "TitleLabel" : "HeadingLabel") }
                    : new Label { Text = value, TextColor = AppColor("TextMuted") });
            }
        }

        if (!(card.HasAction || card.CanRetry))
        {
            Content = body;

            return;
        }

        var action = new Button
        {
            Text = card.CanRetry ? DashboardCard.RetryLabel : card.CurrentActionLabel,
            AutomationId = $"{card.Title}:{(card.CanRetry ? "retry" : "action")}",
            HorizontalOptions = LayoutOptions.Start,
            Margin = new Thickness(0, 8, 0, 0),
        };

        if (!(isPrimary || card.CanRetry))
        {
            action.Style = AppStyle("SecondaryButton");
        }

        action.Clicked += (_, _) => _ = onAction(card);
        body.Add(action);

        Content = body;
    }

    private void BuildLink(DashboardCard card, Func<DashboardCard, Task> onAction)
    {
        Padding = new Thickness(20, 4);

        var row = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto),
            },
            ColumnSpacing = 12,
            MinimumHeightRequest = 56,
        };

        row.Add(new Label { Text = card.Title, Style = AppStyle("HeadingLabel"), VerticalOptions = LayoutOptions.Center }, 0);
        row.Add(
            new Image
            {
                Source = "chevron_right",
                WidthRequest = 20,
                HeightRequest = 20,
                VerticalOptions = LayoutOptions.Center,
            },
            1);

        // Transparent button over the row: the tap target, and the source of the pressed look.
        var tap = new Button
        {
            BackgroundColor = Colors.Transparent,
            BorderWidth = 0,
            CornerRadius = 12,
            MinimumHeightRequest = 0,
            AutomationId = $"{card.Title}:action",
        };

        SemanticProperties.SetDescription(tap, $"{card.Title}. {card.ActionLabel}");

        tap.Pressed += (_, _) =>
        {
            BackgroundColor = AppColor("PrimarySoft");
            Stroke = new SolidColorBrush(AppColor("Primary"));
        };

        tap.Released += (_, _) =>
        {
            BackgroundColor = AppColor("Surface");
            Stroke = new SolidColorBrush(AppColor("Border"));
        };

        tap.Clicked += (_, _) => _ = onAction(card);

        Content = new Grid { Children = { row, tap } };
    }

    private static Style AppStyle(string key) => (Style)Application.Current!.Resources[key];

    private static Color AppColor(string key) => (Color)Application.Current!.Resources[key];
}
