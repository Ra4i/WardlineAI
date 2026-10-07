using WardlineAI.Maui.Controls;

namespace WardlineAI.Maui.Pages.Diary;

public sealed class DiaryPage : ContentPage
{
    // The craving scale is 11 cells wide; six per row keeps each one above 48dp.
    private const int CravingColumns = 6;

    // Keeps the sticky save bar clear of the floating SOS button (56dp + 16dp margin + gap).
    private const double SosClearance = 88;

    private readonly DiaryService _diary;
    private readonly DiaryInsightsService _insights;
    private readonly DiaryDraftSync _sync;
    private readonly TimeProvider _clock;

    private readonly DiaryInsightsPanel _panel = new();

    private DiaryDraft _draft = new();

    private DiaryEntry? _editing;

    private readonly SegmentedControl _mood;
    private readonly Label _moodValue = ValueLabel();

    private readonly SegmentedControl _craving;
    private readonly Label _cravingValue = ValueLabel();

    private readonly SegmentedControl _usedToday;

    private readonly FlexLayout _triggerTags = TagFlow();
    private readonly FlexLayout _helpedTags = TagFlow();
    private readonly Entry _triggerInput = TagInput();
    private readonly Entry _helpedInput = TagInput();

    private readonly BorderlessEditor _note = new()
    {
        Placeholder = DiaryLabels.NotePlaceholder,
        HeightRequest = 96,
    };

    private readonly Button _save = new() { Text = DiaryLabels.Save, AutomationId = "diary:save" };
    private readonly Label _status = new() { HorizontalTextAlignment = TextAlignment.Center };
    private readonly Border _statusChip;
    private readonly Border _draftNote;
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

        _mood = new SegmentedControl(
            [.. Enumerable.Range(DiaryScales.MoodMin, DiaryScales.MoodMax - DiaryScales.MoodMin + 1).Select(v => v.ToString())],
            index => string.Format(DiaryLabels.ScaleOption, DiaryLabels.Mood, index + DiaryScales.MoodMin, DiaryScales.MoodMax),
            DiaryLabels.Selected,
            DiaryScales.MoodMax - DiaryScales.MoodMin + 1,
            index => OnMood(index + DiaryScales.MoodMin));

        _craving = new SegmentedControl(
            [.. Enumerable.Range(DiaryScales.CravingMin, DiaryScales.CravingMax - DiaryScales.CravingMin + 1).Select(v => v.ToString())],
            index => string.Format(DiaryLabels.ScaleOption, DiaryLabels.Craving, index + DiaryScales.CravingMin, DiaryScales.CravingMax),
            DiaryLabels.Selected,
            CravingColumns,
            index => OnCraving(index + DiaryScales.CravingMin));

        _usedToday = new SegmentedControl(
            [DiaryLabels.Yes, DiaryLabels.No],
            index => $"{DiaryLabels.UsedToday} {(index == 0 ? DiaryLabels.Yes : DiaryLabels.No)}",
            DiaryLabels.Selected,
            2,
            index => OnUsedToday(index == 0));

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

        _statusChip = new Border
        {
            Style = AppResources.StyleOf("Chip"),
            HorizontalOptions = LayoutOptions.Fill,
            IsVisible = false,
            Content = _status,
        };

        _draftNote = new Border
        {
            Style = AppResources.StyleOf("Chip"),
            Padding = new Thickness(12, 4),
            IsVisible = false,
            Content = Caption(DiaryLabels.DraftRecovered),
        };

        var form = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(16, 16, 16, 24),
                Spacing = 24,
                Children =
                {
                    new VerticalStackLayout
                    {
                        Spacing = 8,
                        Children =
                        {
                            new Label { Text = DiaryLabels.Question, Style = AppResources.StyleOf("TitleLabel") },
                            _draftNote,
                        },
                    },
                    Section(DiaryLabels.Mood, _moodValue, _mood, EndLabels(
                        $"{DiaryScales.MoodMin} – {DiaryLabels.MoodLow}",
                        $"{DiaryScales.MoodMax} – {DiaryLabels.MoodHigh}")),
                    Section(DiaryLabels.Craving, _cravingValue, _craving, EndLabels(
                        $"{DiaryScales.CravingMin} – {DiaryLabels.CravingLow}",
                        $"{DiaryScales.CravingMax} – {DiaryLabels.CravingHigh}")),
                    Section(DiaryLabels.UsedToday, null, _usedToday),
                    TagSection(DiaryLabels.Triggers, _triggerTags, _triggerInput, () => _draft.Triggers, RenderTriggerTags),
                    TagSection(DiaryLabels.WhatHelped, _helpedTags, _helpedInput, () => _draft.WhatHelped, RenderHelpedTags),
                    Section(DiaryLabels.Note, null, new Border
                    {
                        Style = AppResources.StyleOf("InputFrame"),
                        Content = _note,
                    }),

                    new Label { Text = DiaryLabels.Insights, Style = AppResources.StyleOf("HeadingLabel") },
                    _insightCards,

                    new Label { Text = DiaryLabels.History, Style = AppResources.StyleOf("HeadingLabel") },
                    _history,
                },
            },
        };

        // The save button lives outside the scroll area so it is always reachable.
        var saveBar = new Grid
        {
            BackgroundColor = AppResources.ColorOf("Surface"),
            RowDefinitions = { new RowDefinition(1), new RowDefinition(GridLength.Auto) },
        };

        saveBar.Add(new BoxView { Color = AppResources.ColorOf("Border") }, 0, 0);
        saveBar.Add(
            new VerticalStackLayout
            {
                Padding = new Thickness(16, 12, SosClearance, 28),
                Spacing = 8,
                Children = { _statusChip, _save },
            },
            0,
            1);

        var page = new Grid { RowDefinitions = { new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto) } };

        page.Add(form, 0, 0);
        page.Add(saveBar, 0, 1);

        Content = page;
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
            _insightCards.Add(Caption(message));

            if (_panel.CanRetry)
            {
                _insightCards.Add(RetryButton(() => _ = LoadInsightsAsync()));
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
            Style = AppResources.StyleOf("Card"),
            Content = new VerticalStackLayout
            {
                Spacing = 6,
                Children =
                {
                    new Label { Text = insight.Statement },
                    Caption(insight.Strategy),
                },
            },
        };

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
                _history.Add(EmptyHistory());

                return;
            }

            foreach (var entry in page.Entries)
            {
                _history.Add(EntryCard(entry));
            }
        }
        catch (Exception)
        {
            _history.Add(Caption(DiaryLabels.HistoryFailed));
            _history.Add(RetryButton(() => _ = LoadHistoryAsync()));
        }
    }

    private static Border EmptyHistory() =>
        new()
        {
            Style = AppResources.StyleOf("Card"),
            AutomationId = "diary:empty",
            Padding = new Thickness(16, 24),
            Content = new Label
            {
                Text = DiaryLabels.NoEntriesYet,
                HorizontalTextAlignment = TextAlignment.Center,
                TextColor = AppResources.ColorOf("TextMuted"),
            },
        };

    private Border EntryCard(DiaryEntry entry)
    {
        var top = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
        };

        top.Add(
            new VerticalStackLayout
            {
                Spacing = 2,
                VerticalOptions = LayoutOptions.Center,
                Children =
                {
                    new Label { Text = $"{entry.EntryDate:dd.MM.yyyy}", Style = AppResources.StyleOf("HeadingLabel") },
                    Caption(entry.UsedToday ? DiaryLabels.UsedYes : DiaryLabels.UsedNo),
                },
            },
            0,
            0);

        if (entry.IsEditable)
        {
            var edit = new Button
            {
                Text = DiaryLabels.Update,
                Style = AppResources.StyleOf("TextButton"),
                VerticalOptions = LayoutOptions.Center,
            };

            edit.Clicked += (_, _) => BeginEdit(entry);

            top.Add(edit, 1, 0);
        }

        var meters = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 16,
        };

        meters.Add(Meter(DiaryLabels.Mood, entry.Mood, DiaryScales.MoodMax), 0, 0);
        meters.Add(Meter(DiaryLabels.Craving, entry.Craving, DiaryScales.CravingMax), 1, 0);

        var body = new VerticalStackLayout { Spacing = 8, Children = { top, meters } };

        if (entry.Triggers.Count > 0)
        {
            body.Add(Caption($"{DiaryLabels.Triggers} {string.Join(" · ", entry.Triggers)}"));
        }

        if (entry.WhatHelped.Count > 0)
        {
            body.Add(Caption($"{DiaryLabels.WhatHelped} {string.Join(" · ", entry.WhatHelped)}"));
        }

        if (!string.IsNullOrWhiteSpace(entry.Note))
        {
            body.Add(Caption(entry.Note));
        }

        return new Border
        {
            Style = AppResources.StyleOf("ListItem"),
            Content = body,
        };
    }

    // The number is always written out; the bar is a second cue that is not colour-only.
    // Filled cells equal the value on both scales (mood 1-5, craving 0-10).
    private static VerticalStackLayout Meter(string title, int value, int max)
    {
        var bar = new Grid { ColumnSpacing = 2, VerticalOptions = LayoutOptions.Center };

        for (var cell = 1; cell <= max; cell++)
        {
            bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

            bar.Add(
                new BoxView
                {
                    HeightRequest = 8,
                    CornerRadius = 4,
                    Color = AppResources.ColorOf(cell <= value ? "Primary" : "Border"),
                },
                cell - 1,
                0);
        }

        var reading = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 8,
        };

        reading.Add(new Label { Text = $"{value}/{max}", FontAttributes = FontAttributes.Bold }, 0, 0);
        reading.Add(bar, 1, 0);

        var meter = new VerticalStackLayout { Spacing = 2, Children = { Caption(title), reading } };

        SemanticProperties.SetDescription(meter, string.Format(DiaryLabels.ScaleOption, title, value, max));

        return meter;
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
        _moodValue.Text = _draft.Mood is { } mood ? $"{mood} / {DiaryScales.MoodMax}" : DiaryLabels.Unanswered;
        _mood.Select(_draft.Mood is { } picked ? picked - DiaryScales.MoodMin : null);

        RenderSaveState();
    }

    private void RenderCraving()
    {
        _cravingValue.Text = _draft.Craving is { } craving ? $"{craving} / {DiaryScales.CravingMax}" : DiaryLabels.Unanswered;
        _craving.Select(_draft.Craving is { } picked ? picked - DiaryScales.CravingMin : null);

        RenderSaveState();
    }

    private void RenderUsedToday()
    {
        _usedToday.Select(_draft.UsedToday is { } used ? (used ? 0 : 1) : null);

        RenderSaveState();
    }

    private void RenderTriggerTags() =>
        RenderTags(_triggerTags, _draft.Triggers, DiaryLabels.TriggerPresets, RenderTriggerTags);

    private void RenderHelpedTags() =>
        RenderTags(_helpedTags, _draft.WhatHelped, DiaryLabels.HelpedPresets, RenderHelpedTags);

    // Suggestions and the user's own words share one list. A chip is filled and bold
    // when chosen; tapping it again takes it back out.
    private void RenderTags(FlexLayout host, List<string> tags, IReadOnlyList<string> presets, Action render)
    {
        host.Clear();

        var shown = presets
            .Concat(tags.Where(tag => !presets.Contains(tag, StringComparer.OrdinalIgnoreCase)));

        foreach (var text in shown)
        {
            var chosen = tags.FirstOrDefault(tag => string.Equals(tag, text, StringComparison.OrdinalIgnoreCase));

            host.Add(TagChip(text, chosen is not null, async () =>
            {
                if (chosen is not null)
                {
                    RemoveTag(tags, chosen, render);
                }
                else if (DiaryDraft.TryAddTag(tags, text))
                {
                    render();
                    await PersistAsync();
                }
            }));
        }
    }

    private static Border TagChip(string text, bool selected, Action tapped)
    {
        var chip = new Border
        {
            Style = AppResources.StyleOf("Chip"),
            MinimumHeightRequest = 48,
            Margin = new Thickness(0, 0, 8, 8),
            BackgroundColor = AppResources.ColorOf(selected ? "PrimarySoft" : "Surface"),
            Stroke = AppResources.ColorOf(selected ? "Primary" : "InputBorder"),
            StrokeThickness = selected ? 2 : 1,
            Content = new Label
            {
                Text = text,
                VerticalOptions = LayoutOptions.Center,
                FontAttributes = selected ? FontAttributes.Bold : FontAttributes.None,
            },
        };

        SemanticProperties.SetDescription(chip, selected ? $"{text}, {DiaryLabels.Selected}" : text);

        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => tapped();

        chip.GestureRecognizers.Add(tap);

        return chip;
    }

    // A disabled button keeps its fill on Android, so dim it to make the state visible.
    private void RenderSaveState()
    {
        _save.IsEnabled = !_busy && _draft.IsComplete;
        _save.Opacity = _save.IsEnabled ? 1 : 0.5;
    }

    // The recovered-draft note sits quietly under the title; everything else is
    // a short confirmation above the save button.
    private void ShowStatus(string? message)
    {
        var recovered = message == DiaryLabels.DraftRecovered;

        _draftNote.IsVisible = recovered;
        _status.Text = recovered ? null : message;
        _statusChip.IsVisible = message is not null && !recovered;

        // "Saved" is only a moment of reassurance; it should not linger under a fresh form.
        if (message == DiaryLabels.Saved)
        {
            Dispatcher.DispatchDelayed(TimeSpan.FromSeconds(4), () =>
            {
                if (_status.Text == DiaryLabels.Saved)
                {
                    ShowStatus(null);
                }
            });
        }
    }

    private static VerticalStackLayout Section(string title, Label? value, params IView[] content)
    {
        var heading = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
        };

        heading.Add(new Label { Text = title, Style = AppResources.StyleOf("HeadingLabel") }, 0, 0);

        if (value is not null)
        {
            heading.Add(value, 1, 0);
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
        FlexLayout chips,
        Entry input,
        Func<List<string>> tags,
        Action render)
    {
        var add = new Button
        {
            Text = DiaryLabels.AddTag,
            Style = AppResources.StyleOf("SecondaryButton"),
        };

        add.Clicked += (_, _) => AddTag(tags(), input, render);

        var entryRow = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 8,
        };

        entryRow.Add(new Border { Style = AppResources.StyleOf("InputFrame"), Content = input }, 0, 0);
        entryRow.Add(add, 1, 0);

        return Section(title, null, chips, entryRow);
    }

    private static FlexLayout TagFlow() => new() { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };

    private static Entry TagInput() => new BorderlessEntry { Placeholder = DiaryLabels.TagPlaceholder };

    private static Grid EndLabels(string low, string high)
    {
        var row = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) },
        };

        row.Add(Caption(low), 0, 0);

        var right = Caption(high);
        right.HorizontalTextAlignment = TextAlignment.End;

        row.Add(right, 1, 0);

        return row;
    }

    private static Button RetryButton(Action retry)
    {
        var button = new Button
        {
            Text = DiaryLabels.Retry,
            Style = AppResources.StyleOf("SecondaryButton"),
            HorizontalOptions = LayoutOptions.Start,
        };

        button.Clicked += (_, _) => retry();

        return button;
    }

    private static Label ValueLabel() =>
        new()
        {
            Text = DiaryLabels.Unanswered,
            FontAttributes = FontAttributes.Bold,
            TextColor = AppResources.ColorOf("Primary"),
            VerticalOptions = LayoutOptions.Center,
        };

    private static Label Caption(string text) =>
        new() { Text = text, Style = AppResources.StyleOf("CaptionLabel") };
}
