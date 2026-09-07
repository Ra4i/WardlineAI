using WardlineAI.Maui.Controls.Charts;
using WardlineAI.Maui.Services.Progress;

namespace WardlineAI.Maui.Pages.Progress;

// The recovery diary and the plan turned into pictures: how long since the
// last use, how mood has moved, how much of the plan is getting done, and —
// once something populates them — sleep and activity.
//
// The page is deliberately thin, the same way DiaryPage is: what counts as a
// streak, which days belong on the mood trend, which days earn a completion
// bar are all in ProgressCalculations, where a test can reach them without a
// device. This file only asks for a range, draws whatever came back, and
// says plainly when there is not enough of it yet.
public sealed class ProgressPage : ContentPage
{
    private readonly ProgressService _progress;
    private readonly ProgressPanel _panel = new();

    private readonly Dictionary<string, Button> _rangeButtons = [];
    private readonly HorizontalStackLayout _rangeRow = new() { Spacing = 8 };
    private readonly VerticalStackLayout _body = new() { Spacing = 20 };

    private string _range = ProgressRanges.Default;
    private bool _loading;

    public ProgressPage(ProgressService progress)
    {
        _progress = progress;

        Title = ScreenLabels.Progress;

        BuildRangeRow();

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                // Clears the floating SOS button, which sits over the bottom
                // right of every screen.
                Padding = new Thickness(16, 16, 16, 112),
                Spacing = 20,
                Children = { _rangeRow, _body },
            },
        };
    }

    // Reloaded on every appearance, like the dashboards: a plan finished or a
    // diary entry written on another screen should be reflected the moment
    // someone comes back to look at their progress, not only on cold start.
    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await LoadAsync();
    }

    private void BuildRangeRow()
    {
        foreach (var range in ProgressRanges.All)
        {
            var chosen = range;
            var button = new Button { Text = ProgressLabels.RangeLabel(range) };

            button.Clicked += (_, _) =>
            {
                if (_range == chosen)
                {
                    return;
                }

                _range = chosen;
                _ = LoadAsync();
            };

            _rangeButtons[range] = button;
            _rangeRow.Add(button);
        }

        RenderRangeRow();
    }

    private void RenderRangeRow()
    {
        foreach (var (range, button) in _rangeButtons)
        {
            button.Opacity = range == _range ? 1 : 0.45;
        }
    }

    private async Task LoadAsync()
    {
        if (_loading)
        {
            return;
        }

        _loading = true;

        _panel.Loading(_range);
        Render();

        try
        {
            _panel.Show(await _progress.GetAsync(_range));
        }
        catch (Exception)
        {
            _panel.Failed();
        }

        _loading = false;

        Render();
    }

    private void Render()
    {
        RenderRangeRow();

        _body.Clear();

        switch (_panel.State)
        {
            case ProgressPanel.PanelState.Loading:
                _body.Add(new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Start });

                return;

            case ProgressPanel.PanelState.Error:
                _body.Add(Muted(ProgressLabels.Failed));
                _body.Add(RetryButton());

                return;

            // The ordinary state for a new account. Never rendered as an empty
            // or broken chart — the message is the whole of what is shown.
            case ProgressPanel.PanelState.Empty:
                _body.Add(Muted(ProgressLabels.NotEnoughHistory));

                return;
        }

        var snapshots = _panel.Snapshots;

        _body.Add(StreakSection(snapshots));
        _body.Add(MoodSection(snapshots));
        _body.Add(CompletionSection(snapshots));

        // Hidden entirely rather than shown empty — see
        // ProgressCalculations.HasSleepActivityData for why this is expected
        // to be the common case today.
        if (ProgressCalculations.HasSleepActivityData(snapshots))
        {
            _body.Add(SleepActivitySection(snapshots));
        }
    }

    private Button RetryButton()
    {
        var retry = new Button { Text = ProgressLabels.Retry, HorizontalOptions = LayoutOptions.Start };

        retry.Clicked += (_, _) => _ = LoadAsync();

        return retry;
    }

    private static Border StreakSection(IReadOnlyList<ProgressSnapshot> snapshots)
    {
        var days = ProgressCalculations.StreakDays(snapshots);

        return CardSection(ProgressLabels.Streak, new Label
        {
            Text = ProgressLabels.StreakValue(days),
            FontSize = 28,
            FontAttributes = FontAttributes.Bold,
        });
    }

    // At least two points before this draws a line: one point is a fact, not
    // yet a trend, and the honest thing to say about one day's mood is the
    // same "not enough yet" the screen says about no days at all.
    private static Border MoodSection(IReadOnlyList<ProgressSnapshot> snapshots)
    {
        var segments = ProgressCalculations.MoodSegments(snapshots);

        if (segments.Sum(segment => segment.Count) < 2)
        {
            return CardSection(ProgressLabels.MoodTrend, Muted(ProgressLabels.NotEnoughForChart));
        }

        return CardSection(ProgressLabels.MoodTrend, new GraphicsView
        {
            Drawable = new LineChartDrawable(segments, DiaryScales.MoodMin, DiaryScales.MoodMax),
            HeightRequest = 120,
        });
    }

    private static Border CompletionSection(IReadOnlyList<ProgressSnapshot> snapshots)
    {
        var points = ProgressCalculations.CompletionRatePoints(snapshots);

        if (points.Count == 0)
        {
            return CardSection(ProgressLabels.CompletionRate, Muted(ProgressLabels.NotEnoughForChart));
        }

        return CardSection(ProgressLabels.CompletionRate, new GraphicsView
        {
            Drawable = new BarChartDrawable([.. points.Select(point => (point.Date, point.Rate))], 1.0),
            HeightRequest = 120,
        });
    }

    private static Border SleepActivitySection(IReadOnlyList<ProgressSnapshot> snapshots)
    {
        var sleep = ProgressCalculations.SleepPoints(snapshots);
        var activity = ProgressCalculations.ActivityPoints(snapshots);

        var body = new VerticalStackLayout { Spacing = 12 };

        if (sleep.Count > 0)
        {
            body.Add(Muted(ProgressLabels.Sleep));
            body.Add(new GraphicsView
            {
                Drawable = new BarChartDrawable(
                    [.. sleep.Select(point => (point.Date, point.Hours))], sleep.Max(point => point.Hours)),
                HeightRequest = 80,
            });
        }

        if (activity.Count > 0)
        {
            body.Add(Muted(ProgressLabels.Activity));
            body.Add(new GraphicsView
            {
                Drawable = new BarChartDrawable(
                    [.. activity.Select(point => (point.Date, point.Minutes))], activity.Max(point => point.Minutes)),
                HeightRequest = 80,
            });
        }

        return CardSection(ProgressLabels.SleepActivity, body);
    }

    private static Border CardSection(string title, View content) =>
        new()
        {
            Padding = 12,
            StrokeThickness = 1,
            Stroke = Color.FromArgb("#40808080"),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            Content = new VerticalStackLayout
            {
                Spacing = 8,
                Children = { new Label { Text = title, FontAttributes = FontAttributes.Bold }, content },
            },
        };

    private static Label Muted(string text) =>
        new() { Text = text, FontSize = 13, Opacity = 0.7 };
}
