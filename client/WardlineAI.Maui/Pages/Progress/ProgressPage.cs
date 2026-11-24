using WardlineAI.Maui.Controls;
using WardlineAI.Maui.Controls.Charts;

namespace WardlineAI.Maui.Pages.Progress;

public sealed class ProgressPage : ContentPage
{
    private readonly ProgressService _progress;
    private readonly ProgressPanel _panel = new();

    private readonly SegmentedControl _rangeRow;
    private readonly VerticalStackLayout _body = new() { Spacing = 20 };

    private string _range = ProgressRanges.Default;
    private bool _loading;

    public ProgressPage(ProgressService progress)
    {
        _progress = progress;

        Title = ScreenLabels.Progress;

        _rangeRow = new SegmentedControl(
            [.. ProgressRanges.All.Select(ProgressLabels.RangeLabel)],
            index => ProgressLabels.RangeLabel(ProgressRanges.All[index]),
            DiaryLabels.Selected,
            ProgressRanges.All.Length,
            OnRangePicked);

        RenderRangeRow();

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(16, 16, 16, ScreenInsets.SosBottom),
                Spacing = 20,
                Children = { _rangeRow, _body },
            },
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await LoadAsync();
    }

    private void OnRangePicked(int index)
    {
        var chosen = ProgressRanges.All[index];

        if (_range == chosen)
        {
            return;
        }

        _range = chosen;
        _ = LoadAsync();
    }

    private void RenderRangeRow() => _rangeRow.Select(Array.IndexOf(ProgressRanges.All, _range));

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
                _body.Add(Note(ProgressLabels.Failed));
                _body.Add(RetryButton());

                return;

            case ProgressPanel.PanelState.Empty:
                _body.Add(Note(ProgressLabels.NotEnoughHistory));

                return;
        }

        var snapshots = _panel.Snapshots;

        _body.Add(StreakSection(snapshots));
        _body.Add(MoodSection(snapshots));
        _body.Add(CompletionSection(snapshots));

        if (ProgressCalculations.HasSleepActivityData(snapshots))
        {
            _body.Add(SleepActivitySection(snapshots));
        }
    }

    private Button RetryButton()
    {
        var retry = new Button
        {
            Text = ProgressLabels.Retry,
            Style = AppResources.StyleOf("SecondaryButton"),
            HorizontalOptions = LayoutOptions.Start,
        };

        retry.Clicked += (_, _) => _ = LoadAsync();

        return retry;
    }

    private static Border StreakSection(IReadOnlyList<ProgressSnapshot> snapshots)
    {
        var days = ProgressCalculations.StreakDays(snapshots);

        return CardSection(ProgressLabels.Streak, new Label
        {
            Text = ProgressLabels.StreakValue(days),
            Style = AppResources.StyleOf("TitleLabel"),
        });
    }

    private static Border MoodSection(IReadOnlyList<ProgressSnapshot> snapshots)
    {
        var segments = ProgressCalculations.MoodSegments(snapshots);

        if (segments.Sum(segment => segment.Count) < 2)
        {
            return CardSection(ProgressLabels.MoodTrend, Caption(ProgressLabels.NotEnoughForChart));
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
            return CardSection(ProgressLabels.CompletionRate, Caption(ProgressLabels.NotEnoughForChart));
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
            body.Add(Caption(ProgressLabels.Sleep));
            body.Add(new GraphicsView
            {
                Drawable = new BarChartDrawable(
                    [.. sleep.Select(point => (point.Date, point.Hours))], sleep.Max(point => point.Hours)),
                HeightRequest = 80,
            });
        }

        if (activity.Count > 0)
        {
            body.Add(Caption(ProgressLabels.Activity));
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
            Style = AppResources.StyleOf("Card"),
            Content = new VerticalStackLayout
            {
                Spacing = 8,
                Children = { new Label { Text = title, Style = AppResources.StyleOf("HeadingLabel") }, content },
            },
        };

    // A state message (not enough history, load failed) in its own calm card.
    private static Border Note(string text) =>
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

    private static Label Caption(string text) =>
        new() { Text = text, Style = AppResources.StyleOf("CaptionLabel") };
}
