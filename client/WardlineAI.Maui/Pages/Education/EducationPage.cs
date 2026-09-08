namespace WardlineAI.Maui.Pages.Education;

// The content library, browsed as a list grouped by category — TASK-029.
// One class shared by all three modes: what differs between them is only
// which mode string the API is asked to filter by, the same reasoning
// DashboardPage's own mode split follows, so there is no reason for the
// screen kind itself to differ.
//
// Built in code rather than XAML, the same reasoning ActionPlanPage and
// TrustedContactsPage give: the list is rebuilt per load, so bindings would
// be more machinery than the screen contains.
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
                // Clears the floating SOS button, which sits over every page.
                Padding = new Thickness(24, 24, 24, 112),
                Children = { _list },
            },
        };

        ShowLoading();
    }

    // Reloaded every time the screen is shown, the same reasoning
    // DashboardPage gives: these tab pages are singletons, so a stale list
    // from a previous visit would otherwise outlive whatever changed it.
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

    // ---- The states ---------------------------------------------------------

    private void ShowLoading() =>
        Show(new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Center });

    private void ShowError() =>
        Show(
            new Label
            {
                Text = EducationLabels.LoadFailed,
                FontSize = 16,
                HorizontalTextAlignment = TextAlignment.Center,
            },
            new Button
            {
                Text = EducationLabels.Retry,
                AutomationId = "education:retry",
                HorizontalOptions = LayoutOptions.Center,
                Command = new Command(async () => await LoadAsync()),
            });

    private void ShowItems(IReadOnlyList<EducationItem> items)
    {
        if (items.Count == 0)
        {
            Show(new Label
            {
                Text = EducationLabels.Empty,
                FontSize = 16,
                HorizontalTextAlignment = TextAlignment.Center,
            });

            return;
        }

        var content = new List<IView>();

        foreach (var group in items.GroupBy(item => item.Category ?? EducationLabels.Uncategorised))
        {
            content.Add(new Label
            {
                Text = group.Key,
                FontSize = 13,
                FontAttributes = FontAttributes.Bold,
                Opacity = 0.7,
                Margin = new Thickness(0, 8, 0, 0),
            });

            content.AddRange(group.Select(ItemCard));
        }

        Show([.. content]);
    }

    private View ItemCard(EducationItem item)
    {
        var lines = new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                new Label { Text = EducationLabels.TypeLabel(item.ContentType), FontSize = 12, Opacity = 0.65 },
                new Label
                {
                    Text = item.Title,
                    AutomationId = $"education:item:{item.ContentId}",
                    FontSize = 17,
                    FontAttributes = FontAttributes.Bold,
                },
            },
        };

        var card = new Border
        {
            Padding = new Thickness(16),
            StrokeThickness = 1,
            Stroke = Color.FromArgb("#40808080"),
            Content = lines,
        };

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
