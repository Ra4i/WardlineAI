using WardlineAI.Maui.Controls;

namespace WardlineAI.Maui.Pages.Education;

public abstract class EducationPage : ContentPage
{
    private readonly AppMode _mode;
    private readonly EducationService _education;
    private readonly EducationSelection _selection;
    private readonly SubstanceDirectory _substances;
    private readonly VerticalStackLayout _list = new() { Spacing = 12 };
    private readonly VerticalStackLayout _substanceResults = new() { Spacing = 12 };

    // Kept across reloads, so coming back from an entry keeps what was typed.
    private readonly Entry _substanceSearch = new BorderlessEntry
    {
        Placeholder = SubstanceLabels.SearchPlaceholder,
        AutomationId = "education:substance-search",
        ClearButtonVisibility = ClearButtonVisibility.WhileEditing,
    };

    private readonly Border _substanceSearchFrame;

    private IReadOnlyList<SubstanceEntry> _substanceEntries = [];
    private string? _shownSignature;
    private bool _busy;

    protected EducationPage(
        AppMode mode, EducationService education, EducationSelection selection, SubstanceDirectory substances)
    {
        _mode = mode;
        _education = education;
        _selection = selection;
        _substances = substances;

        _substanceSearchFrame = new Border { Style = AppResources.StyleOf("InputFrame"), Content = _substanceSearch };
        _substanceSearch.TextChanged += (_, _) => ShowSubstances();

        Title = ScreenLabels.Education;
        Shell.SetNavBarIsVisible(this, true);

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(16, 16, 16, ScreenInsets.SosBottom),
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

        // A reload that brings back what is already on screen leaves it alone,
        // so returning from an item keeps the scroll position and the search.
        if (_shownSignature is null)
        {
            ShowLoading();
        }

        try
        {
            var items = await _education.GetAsync(AppModes.ToWire(_mode));
            var signature = Signature(items);

            if (signature != _shownSignature)
            {
                ShowItems(items);
                _shownSignature = signature;
            }
        }
        catch (Exception)
        {
            _shownSignature = null;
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
        _substanceEntries = SubstanceCatalog.From(items);
        _substances.Remember(_substanceEntries);

        var others = items.Where(item => item.ContentType != EducationContentTypes.Substance).ToList();

        if (others.Count == 0 && _substanceEntries.Count == 0)
        {
            Show(StateCard(EducationLabels.Empty));

            return;
        }

        var content = new List<IView>();

        foreach (var group in others.GroupBy(item => item.Category ?? EducationLabels.Uncategorised))
        {
            content.Add(GroupHeading(group.Key));
            content.AddRange(group.Select(ItemCard));
        }

        if (_substanceEntries.Count > 0)
        {
            content.Add(GroupHeading(SubstanceLabels.SectionTitle));
            content.Add(new Label { Text = SubstanceLabels.SectionIntro, Style = AppResources.StyleOf("CaptionLabel") });
            content.Add(_substanceSearchFrame);
            content.Add(_substanceResults);

            ShowSubstances();
        }

        Show([.. content]);
    }

    private static Label GroupHeading(string text) =>
        new()
        {
            Text = text,
            Style = AppResources.StyleOf("HeadingLabel"),
            Margin = new Thickness(0, 8, 0, 0),
        };

    private void ShowSubstances()
    {
        _substanceResults.Clear();

        var matches = SubstanceCatalog.Search(_substanceEntries, _substanceSearch.Text);

        if (matches.Count == 0)
        {
            _substanceResults.Add(new Label
            {
                Text = SubstanceLabels.NoMatches,
                TextColor = AppResources.ColorOf("TextMuted"),
                HorizontalTextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 8),
            });

            return;
        }

        foreach (var entry in matches)
        {
            _substanceResults.Add(SubstanceCard(entry));
        }
    }

    // Same card as the other items, with the substance's category in the chip.
    private static View SubstanceCard(SubstanceEntry entry)
    {
        var category = SubstanceLabels.CategoryLabel(entry.Category);

        var card = TappableCard(category, entry.Title, $"education:substance:{entry.Slug}");

        card.GestureRecognizers.Add(Tap(async () => await AppNavigator.GoAsync(AppRoutes.SubstanceFor(entry.Slug))));

        return card;
    }

    private static TapGestureRecognizer Tap(Func<Task> action)
    {
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await action();

        return tap;
    }

    // What the server sent, compared as text: equal means nothing to redraw.
    private static string Signature(IReadOnlyList<EducationItem> items) =>
        string.Join('\n', items.Select(item => $"{item.ContentId}|{item.Title}|{item.Category}|{item.ContentType}|{item.Body.GetRawText()}"));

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

    private View ItemCard(EducationItem item)
    {
        var card = TappableCard(
            EducationLabels.TypeLabel(item.ContentType), item.Title, $"education:item:{item.ContentId}");

        card.GestureRecognizers.Add(Tap(async () =>
        {
            _selection.Select(item);
            await AppNavigator.GoAsync(AppRoutes.EducationItem);
        }));

        return card;
    }

    // One card per item: a tag above the title, a chevron to show it opens.
    private static Border TappableCard(string tag, string title, string automationId)
    {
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
                    Content = new Label { Text = tag, Style = AppResources.StyleOf("CaptionLabel") },
                },
                new Label
                {
                    Text = title,
                    AutomationId = automationId,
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

        SemanticProperties.SetDescription(card, $"{tag}: {title}");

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

public sealed class ProblemEducationPage(
    EducationService education, EducationSelection selection, SubstanceDirectory substances)
    : EducationPage(AppMode.Problem, education, selection, substances);

public sealed class ParentEducationPage(
    EducationService education, EducationSelection selection, SubstanceDirectory substances)
    : EducationPage(AppMode.Parent, education, selection, substances);

public sealed class FriendEducationPage(
    EducationService education, EducationSelection selection, SubstanceDirectory substances)
    : EducationPage(AppMode.Friend, education, selection, substances);
