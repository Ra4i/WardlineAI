
namespace WardlineAI.Maui.Pages.Diary;

public sealed class DiaryPage : ContentPage
{
    private readonly DiaryService _diary;
    private readonly DiaryInsightsService _insights;
    private readonly DiaryDraftSync _sync;
    private readonly TimeProvider _clock;

    private readonly DiaryInsightsPanel _panel = new();

    private DiaryDraft _draft = new();

    private DiaryEntry? _editing;

    private readonly HorizontalStackLayout _moodButtons = new() { Spacing = 8 };
    private readonly Label _moodValue = new() { Text = DiaryLabels.Unanswered, FontAttributes = FontAttributes.Bold };

    private readonly Slider _craving = new()
    {
        Minimum = DiaryScales.CravingMin,
        Maximum = DiaryScales.CravingMax,
    };

    private readonly Label _cravingValue = new() { Text = DiaryLabels.Unanswered, FontAttributes = FontAttributes.Bold };

    private readonly Button _usedYes = new() { Text = DiaryLabels.Yes };
    private readonly Button _usedNo = new() { Text = DiaryLabels.No };

    private readonly HorizontalStackLayout _triggerTags = new() { Spacing = 6 };
    private readonly HorizontalStackLayout _helpedTags = new() { Spacing = 6 };
    private readonly Entry _triggerInput = new() { Placeholder = DiaryLabels.TagPlaceholder };
    private readonly Entry _helpedInput = new() { Placeholder = DiaryLabels.TagPlaceholder };

    private readonly Editor _note = new()
    {
        Placeholder = DiaryLabels.NotePlaceholder,
        HeightRequest = 96,
    };

    private readonly Button _save = new() { Text = DiaryLabels.Save };
    private readonly Label _status = new() { IsVisible = false };
    private readonly VerticalStackLayout _insightCards = new() { Spacing = 12 };
    private readonly VerticalStackLayout _history = new() { Spacing = 12 };

    private bool _busy;

    private bool _binding;

    public DiaryPage(
        DiaryService diary,
        DiaryInsightsService insights,
        DiaryDraftSync sync,
        TimeProvider clock)
    {
        _diary = diary;
        _insights = insights;
        _sync = sync;
        _clock = clock;

        Title = ScreenLabels.Diary;

        BuildMoodButtons();

        _craving.ValueChanged += (_, e) => OnCraving((int)Math.Round(e.NewValue));
        _craving.DragCompleted += (_, _) => OnCraving((int)Math.Round(_craving.Value));

        _usedYes.Clicked += (_, _) => OnUsedToday(true);
        _usedNo.Clicked += (_, _) => OnUsedToday(false);

        _note.TextChanged += async (_, e) =>
        {
            if (_binding)
            {
                return;
            }

            _draft.Note = e.NewTextValue;
            await PersistAsync();
        };

        _save.Clicked += (_, _) => _ = SaveAsync();

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(16, 16, 16, 112),
                Spacing = 20,
                Children =
                {
                    new Label { Text = DiaryLabels.Question, FontSize = 22, FontAttributes = FontAttributes.Bold },
                    Section(DiaryLabels.Mood, _moodValue, _moodButtons, RangeLabel(DiaryLabels.MoodLow, DiaryLabels.MoodHigh)),
                    Section(DiaryLabels.Craving, _cravingValue, _craving, RangeLabel(DiaryLabels.CravingLow, DiaryLabels.CravingHigh)),
                    Section(DiaryLabels.UsedToday, null, new HorizontalStackLayout
                    {
                        Spacing = 8,
                        Children = { _usedYes, _usedNo },
                    }),
                    TagSection(DiaryLabels.Triggers, _triggerTags, _triggerInput, DiaryLabels.TriggerPresets, () => _draft.Triggers, RenderTriggerTags),
                    TagSection(DiaryLabels.WhatHelped, _helpedTags, _helpedInput, DiaryLabels.HelpedPresets, () => _draft.WhatHelped, RenderHelpedTags),
                    Section(DiaryLabels.Note, null, _note),
                    _save,
                    _status,

                    new Label { Text = DiaryLabels.Insights, FontSize = 18, FontAttributes = FontAttributes.Bold },
                    _insightCards,

                    new Label { Text = DiaryLabels.History, FontSize = 18, FontAttributes = FontAttributes.Bold },
                    _history,
                },
            },
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        var result = await _sync.SyncAsync();

        _draft = await _sync.CurrentDraftAsync();

        BindDraft();

        if (!_draft.IsEmpty)
        {
            ShowStatus(DiaryLabels.DraftRecovered);
        }
        else if (result.NeedsAttention > 0)
        {
            ShowStatus(DiaryLabels.NeedsAttention);
        }
        else if (result.Waiting > 0)
        {
            ShowStatus(DiaryLabels.QueuedOffline);
        }

        await LoadHistoryAsync();
        await LoadInsightsAsync();
    }

    private async Task LoadInsightsAsync()
    {
        _panel.Loading();
        RenderInsights();

        try
        {
            _panel.Show(await _insights.GetAsync());
        }
        catch (Exception)
        {
            _panel.Failed();
        }

        RenderInsights();
    }

    private void RenderInsights()
    {
        _insightCards.Clear();

        if (_panel.State == DiaryInsightsPanel.PanelState.Loading)
        {
            _insightCards.Add(new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Start });

            return;
        }

        if (_panel.Message is { } message)
        {
            _insightCards.Add(Muted(message));

            if (_panel.CanRetry)
            {
                var retry = new Button { Text = DiaryLabels.Retry, HorizontalOptions = LayoutOptions.Start };
                retry.Clicked += (_, _) => _ = LoadInsightsAsync();

                _insightCards.Add(retry);
            }

            return;
        }

        foreach (var insight in _panel.Insights)
        {
            _insightCards.Add(InsightCard(insight));
        }
    }

    private static Border InsightCard(DiaryInsight insight) =>
        new()
        {
            Padding = 12,
            StrokeThickness = 1,
            Stroke = Color.FromArgb("#40808080"),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            Content = new VerticalStackLayout
            {
                Spacing = 6,
                Children =
                {
                    new Label { Text = insight.Statement },
                    Muted(insight.Strategy),
                },
            },
        };

    private void BuildMoodButtons()
    {
        for (var value = DiaryScales.MoodMin; value <= DiaryScales.MoodMax; value++)
        {
            var mood = value;
            var button = new Button { Text = mood.ToString(), WidthRequest = 52 };

            button.Clicked += (_, _) => OnMood(mood);

            _moodButtons.Add(button);
        }
    }

    private async void OnMood(int mood)
    {
        _draft.Mood = mood;

        RenderMood();
        await PersistAsync();
    }

    private async void OnCraving(int craving)
    {
        if (_binding || !DiaryScales.IsPlausibleCraving(craving))
        {
            return;
        }

        _draft.Craving = craving;

        RenderCraving();
        await PersistAsync();
    }

    private async void OnUsedToday(bool used)
    {
        _draft.UsedToday = used;

        RenderUsedToday();
        await PersistAsync();
    }

    private async void AddTag(List<string> tags, Entry input, Action render)
    {
        if (!DiaryDraft.TryAddTag(tags, input.Text))
        {
            return;
        }

        input.Text = string.Empty;

        render();
        await PersistAsync();
    }

    private async void RemoveTag(List<string> tags, string tag, Action render)
    {
        tags.Remove(tag);

        render();
        await PersistAsync();
    }

    private Task PersistAsync() => _sync.SaveDraftAsync(_draft, _clock.GetUtcNow());

    private async Task SaveAsync()
    {
        if (_busy || !_draft.IsComplete)
        {
            return;
        }

        _busy = true;
        _save.IsEnabled = false;
        _save.Text = DiaryLabels.Saving;

        try
        {
            if (_editing is { } editing)
            {
                await UpdateAsync(editing);
            }
            else
            {
                await SubmitAsync();
            }
        }
        finally
        {
            _busy = false;
            _save.Text = _editing is null ? DiaryLabels.Save : DiaryLabels.Update;
            RenderSaveState();
        }

        await LoadHistoryAsync();
    }

    private async Task SubmitAsync()
    {
        var result = await _sync.SubmitAsync(_draft, _clock.GetUtcNow());

        if (result.Sent > 0)
        {
            _draft = new DiaryDraft();

            BindDraft();
            ShowStatus(DiaryLabels.Saved);

            return;
        }

        ShowStatus(result.NeedsAttention > 0 ? DiaryLabels.NeedsAttention : DiaryLabels.QueuedOffline);
    }

    private async Task UpdateAsync(DiaryEntry editing)
    {
        try
        {
            await _diary.UpdateAsync(editing.EntryId, new UpdateDiaryEntry
            {
                Mood = _draft.Mood,
                Craving = _draft.Craving,
                UsedToday = _draft.UsedToday,
                Triggers = _draft.Triggers,
                WhatHelped = _draft.WhatHelped,
                Note = _draft.Note ?? string.Empty,
            });

            _editing = null;
            _draft = new DiaryDraft();

            await PersistAsync();

            BindDraft();
            ShowStatus(DiaryLabels.Saved);
        }
        catch (DiaryUnreachableException)
        {
            ShowStatus(DiaryLabels.QueuedOffline);
        }
        catch (Exception)
        {
            ShowStatus(DiaryLabels.NeedsAttention);
        }
    }

    private async Task LoadHistoryAsync()
    {
        _history.Clear();

        try
        {
            var page = await _diary.ListAsync();

            if (page.Entries.Count == 0)
            {
                _history.Add(Muted(DiaryLabels.NoEntriesYet));

                return;
            }

            foreach (var entry in page.Entries)
            {
                _history.Add(EntryCard(entry));
            }
        }
        catch (Exception)
        {
            _history.Add(Muted(DiaryLabels.HistoryFailed));

            var retry = new Button { Text = DiaryLabels.Retry, HorizontalOptions = LayoutOptions.Start };
            retry.Clicked += (_, _) => _ = LoadHistoryAsync();

            _history.Add(retry);
        }
    }

    private Border EntryCard(DiaryEntry entry)
    {
        var body = new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                new Label
                {
                    Text = $"{entry.EntryDate:dd.MM.yyyy}",
                    FontAttributes = FontAttributes.Bold,
                },
                Muted($"{DiaryLabels.Mood}: {entry.Mood}/{DiaryScales.MoodMax}   "
                    + $"{DiaryLabels.Craving}: {entry.Craving}/{DiaryScales.CravingMax}"),
                Muted(entry.UsedToday ? DiaryLabels.UsedYes : DiaryLabels.UsedNo),
            },
        };

        if (entry.Triggers.Count > 0)
        {
            body.Add(Muted($"{DiaryLabels.Triggers} {string.Join(" · ", entry.Triggers)}"));
        }

        if (entry.WhatHelped.Count > 0)
        {
            body.Add(Muted($"{DiaryLabels.WhatHelped} {string.Join(" · ", entry.WhatHelped)}"));
        }

        if (!string.IsNullOrWhiteSpace(entry.Note))
        {
            body.Add(Muted(entry.Note));
        }

        if (entry.IsEditable)
        {
            var edit = new Button { Text = DiaryLabels.Update, HorizontalOptions = LayoutOptions.Start };

            edit.Clicked += (_, _) => BeginEdit(entry);

            body.Add(edit);
        }

        return new Border
        {
            Padding = 12,
            StrokeThickness = 1,
            Stroke = Color.FromArgb("#40808080"),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            Content = body,
        };
    }

    private void BeginEdit(DiaryEntry entry)
    {
        _editing = entry;

        _draft = new DiaryDraft
        {
            ClientEntryId = entry.EntryId,
            Mood = entry.Mood,
            Craving = entry.Craving,
            UsedToday = entry.UsedToday,
            Triggers = [.. entry.Triggers],
            WhatHelped = [.. entry.WhatHelped],
            Note = entry.Note,
        };

        BindDraft();
        ShowStatus(null);
    }

    private void BindDraft()
    {
        _binding = true;

        try
        {
            _craving.Value = _draft.Craving ?? DiaryScales.CravingMin;
            _note.Text = _draft.Note ?? string.Empty;
        }
        finally
        {
            _binding = false;
        }

        RenderMood();
        RenderCraving();
        RenderUsedToday();
        RenderTriggerTags();
        RenderHelpedTags();
        RenderSaveState();
    }

    private void RenderMood()
    {
        _moodValue.Text = _draft.Mood?.ToString() ?? DiaryLabels.Unanswered;

        for (var index = 0; index < _moodButtons.Count; index++)
        {
            if (_moodButtons[index] is Button button)
            {
                button.Opacity = _draft.Mood == index + DiaryScales.MoodMin ? 1 : 0.45;
            }
        }

        RenderSaveState();
    }

    private void RenderCraving()
    {
        _cravingValue.Text = _draft.Craving?.ToString() ?? DiaryLabels.Unanswered;

        RenderSaveState();
    }

    private void RenderUsedToday()
    {
        _usedYes.Opacity = _draft.UsedToday == true ? 1 : 0.45;
        _usedNo.Opacity = _draft.UsedToday == false ? 1 : 0.45;

        RenderSaveState();
    }

    private void RenderTriggerTags() => RenderTags(_triggerTags, _draft.Triggers, RenderTriggerTags);

    private void RenderHelpedTags() => RenderTags(_helpedTags, _draft.WhatHelped, RenderHelpedTags);

    private void RenderTags(HorizontalStackLayout host, List<string> tags, Action render)
    {
        host.Clear();

        foreach (var tag in tags)
        {
            var chosen = tag;
            var chip = new Button { Text = $"{chosen} ✕", FontSize = 12 };

            chip.Clicked += (_, _) => RemoveTag(tags, chosen, render);

            host.Add(chip);
        }
    }

    private void RenderSaveState() => _save.IsEnabled = !_busy && _draft.IsComplete;

    private void ShowStatus(string? message)
    {
        _status.Text = message;
        _status.IsVisible = message is not null;
    }

    private static VerticalStackLayout Section(string title, Label? value, params IView[] content)
    {
        var heading = new HorizontalStackLayout
        {
            Spacing = 8,
            Children = { new Label { Text = title, FontAttributes = FontAttributes.Bold } },
        };

        if (value is not null)
        {
            heading.Add(value);
        }

        var section = new VerticalStackLayout { Spacing = 8, Children = { heading } };

        foreach (var child in content)
        {
            section.Add(child);
        }

        return section;
    }

    private VerticalStackLayout TagSection(
        string title,
        HorizontalStackLayout chosen,
        Entry input,
        IReadOnlyList<string> presets,
        Func<List<string>> tags,
        Action render)
    {
        var presetRow = new HorizontalStackLayout { Spacing = 6 };

        foreach (var preset in presets)
        {
            var value = preset;
            var button = new Button { Text = value, FontSize = 12, Opacity = 0.75 };

            button.Clicked += async (_, _) =>
            {
                if (DiaryDraft.TryAddTag(tags(), value))
                {
                    render();
                    await PersistAsync();
                }
            };

            presetRow.Add(button);
        }

        var add = new Button { Text = DiaryLabels.AddTag, HorizontalOptions = LayoutOptions.Start };
        add.Clicked += (_, _) => AddTag(tags(), input, render);

        var entryRow = new VerticalStackLayout { Spacing = 8, Children = { input, add } };

        return Section(
            title,
            null,
            Scroller(chosen),
            Scroller(presetRow),
            entryRow);
    }

    private static ScrollView Scroller(IView content) =>
        new()
        {
            Orientation = ScrollOrientation.Horizontal,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Never,
            Content = (View)content,
        };

    private static Label RangeLabel(string low, string high) =>
        Muted($"{low} → {high}");

    private static Label Muted(string text) =>
        new() { Text = text, FontSize = 13, Opacity = 0.7 };
}
