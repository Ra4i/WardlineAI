using WardlineAI.Maui.Controls;

namespace WardlineAI.Maui.Pages.Guidance;

// Parent mode's guidance tab: fixed cards of general advice, text read from
// Resources/Raw/parent-guidance.json. Uses the shared Card style rather than
// DashboardCardView, which is built for a short value, not a paragraph.
public sealed class ParentGuidancePage : ContentPage
{
    private readonly VerticalStackLayout _list = new() { Spacing = 12 };

    private bool _loaded;

    public ParentGuidancePage()
    {
        Title = ScreenLabels.Guidance;
        Shell.SetNavBarIsVisible(this, true);

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(16, 16, 16, ScreenInsets.SosBottom),
                Children = { _list },
            },
        };

        _list.Add(new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Center });
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (_loaded)
        {
            return;
        }

        try
        {
            await using var stream = await FileSystem.OpenAppPackageFileAsync(GuidanceContent.ParentFile);
            using var reader = new StreamReader(stream);

            Show(GuidanceContent.Parse(await reader.ReadToEndAsync()));
            _loaded = true;
        }
        catch (Exception)
        {
            // The file ships with the app, so this is a packaging bug; still keep SOS one tap away.
            ShowUnavailable();
        }
    }

    private void Show(GuidanceContent content)
    {
        _list.Clear();

        if (!string.IsNullOrWhiteSpace(content.Intro))
        {
            _list.Add(new Label { Text = content.Intro, Style = AppResources.StyleOf("CaptionLabel") });
        }

        foreach (var card in content.Cards)
        {
            _list.Add(CardView(card));
        }
    }

    private void ShowUnavailable()
    {
        _list.Clear();
        _list.Add(new Label { Text = GuidanceLabels.ParentLoadFailed, TextColor = AppResources.ColorOf("TextMuted") });
        _list.Add(ActionButton(ScreenLabels.Sos, AppRoutes.Sos));
    }

    private static Border CardView(GuidanceCard card)
    {
        var body = new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                new Label { Text = card.Title, Style = AppResources.StyleOf("HeadingLabel") },
                new Label { Text = card.Body },
            },
        };

        if (card is { ActionLabel: { } label, ActionRoute: { } route })
        {
            body.Add(ActionButton(label, route));
        }

        return new Border
        {
            Style = AppResources.StyleOf("Card"),
            Padding = new Thickness(20, 16),
            Content = body,
        };
    }

    private static Button ActionButton(string text, string route) =>
        new()
        {
            Text = text,
            AutomationId = $"guidance:{route}",
            Style = AppResources.StyleOf("SecondaryButton"),
            HorizontalOptions = LayoutOptions.Start,
            Margin = new Thickness(0, 8, 0, 0),
            Command = new Command(async () => await AppNavigator.GoAsync(route)),
        };
}
