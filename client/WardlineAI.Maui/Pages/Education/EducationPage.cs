using WardlineAI.Maui.Controls;

namespace WardlineAI.Maui.Pages.Education;

public abstract class EducationPage : ContentPage
{
    private readonly AppMode _mode;
    private readonly EducationService _education;
    private readonly EducationSelection _selection;
    private readonly VerticalStackLayout _list = new() { Spacing = 12 };

    private bool _busy;

    protected EducationPage(AppMode mode, EducationService education, EducationSelection selection)
    {
        _mode = mode;
        _education = education;
        _selection = selection;

        Title = ScreenLabels.Education;
        Shell.SetNavBarIsVisible(this, true);

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(16, 16, 16, 112),
                Children = { _list },
            },
        };

        ShowLoading();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        ShowLoading();

        try
        {
            ShowItems(await _education.GetAsync(AppModes.ToWire(_mode)));
        }
        catch (Exception)
        {
            ShowError();
        }
        finally
        {
            _busy = false;
        }
    }

    private void ShowLoading() =>
        Show(new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Center });

    private void ShowError() =>
        Show(
            StateCard(EducationLabels.LoadFailed),
            new Button
            {
                Text = EducationLabels.Retry,
                AutomationId = "education:retry",
                Style = AppResources.StyleOf("SecondaryButton"),
                HorizontalOptions = LayoutOptions.Center,
                Command = new Command(async () => await LoadAsync()),
            });

    private void ShowItems(IReadOnlyList<EducationItem> items)
    {
        if (items.Count == 0)
        {
            Show(StateCard(EducationLabels.Empty));

            return;
        }

        var content = new List<IView>();

        foreach (var group in items.GroupBy(item => item.Category ?? EducationLabels.Uncategorised))
        {
            content.Add(new Label
            {
                Text = group.Key,
                Style = AppResources.StyleOf("HeadingLabel"),
                Margin = new Thickness(0, 8, 0, 0),
            });

            content.AddRange(group.Select(ItemCard));
        }

        Show([.. content]);
    }

    private static Border StateCard(string text) =>
        new()
        {
            Style = AppResources.StyleOf("Card"),
            Padding = new Thickness(16, 24),
            Content = new Label
            {
                Text = text,
                HorizontalTextAlignment = TextAlignment.Center,
                TextColor = AppResources.ColorOf("TextMuted"),
            },
        };

    // One card per item: a type tag above the title, a chevron to show it opens.
    private View ItemCard(EducationItem item)
    {
        var type = EducationLabels.TypeLabel(item.ContentType);

        var lines = new VerticalStackLayout
        {
            Spacing = 6,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Border
                {
                    Style = AppResources.StyleOf("Chip"),
                    Padding = new Thickness(10, 2),
                    Content = new Label { Text = type, Style = AppResources.StyleOf("CaptionLabel") },
                },
                new Label
                {
                    Text = item.Title,
                    AutomationId = $"education:item:{item.ContentId}",
                    Style = AppResources.StyleOf("HeadingLabel"),
                },
            },
        };

        var row = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 12,
        };

        row.Add(lines, 0, 0);
        row.Add(new Image { Source = "chevron_right", WidthRequest = 20, HeightRequest = 20, VerticalOptions = LayoutOptions.Center }, 1, 0);

        var card = new Border
        {
            Style = AppResources.StyleOf("ListItem"),
            Content = row,
        };

        SemanticProperties.SetDescription(card, $"{type}: {item.Title}");

        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) =>
        {
            _selection.Select(item);
            await AppNavigator.GoAsync(AppRoutes.EducationItem);
        };
        card.GestureRecognizers.Add(tap);

        return card;
    }

    private void Show(params IView[] children)
    {
        _list.Clear();

        foreach (var child in children)
        {
            _list.Add(child);
        }
    }
}

public sealed class ProblemEducationPage(EducationService education, EducationSelection selection)
    : EducationPage(AppMode.Problem, education, selection);

public sealed class ParentEducationPage(EducationService education, EducationSelection selection)
    : EducationPage(AppMode.Parent, education, selection);

public sealed class FriendEducationPage(EducationService education, EducationSelection selection)
    : EducationPage(AppMode.Friend, education, selection);
