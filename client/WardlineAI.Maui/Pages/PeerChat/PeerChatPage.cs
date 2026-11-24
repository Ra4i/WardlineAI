using Microsoft.Maui.Controls.Shapes;
using WardlineAI.Maui.Controls;

namespace WardlineAI.Maui.Pages.PeerChat;

// The parents' chat. All of its behaviour -- the one-time notice, polling every
// few seconds while this screen is open, what each refusal says -- is in
// PeerChatPanel; this page only draws it. Polling starts in OnAppearing and is
// stopped in OnDisappearing, so nothing is requested while the screen is away.
public sealed class PeerChatPage : ContentPage
{
    private const double BubbleMaxWidth = 320;

    private readonly PeerChatPanel _panel;

    private readonly VerticalStackLayout _messages = new() { Spacing = 12 };
    private readonly ScrollView _scroll;
    private readonly VerticalStackLayout _stateArea = new() { Spacing = 12 };
    private readonly ScrollView _stateScroll;
    private readonly View _note;

    // The notice's button. Never inside _stateScroll: it sits in its own Auto
    // row under the scrolling text, so it is on screen however long the text is.
    private readonly Button _accept = new()
    {
        Text = PeerChatLabels.NoticeAccept,
        AutomationId = "peerchat:notice-accept",
        IsVisible = false,
        MinimumHeightRequest = 48,
    };
    private readonly Label _status = new() { IsVisible = false, AutomationId = "peerchat:status" };

    private readonly Editor _input = new BorderlessEditor
    {
        Placeholder = PeerChatLabels.InputPlaceholder,
        AutoSize = EditorAutoSizeOption.TextChanges,
        MaximumHeightRequest = 120,
        BackgroundColor = Colors.Transparent,
        MaxLength = PeerChatLabels.MaxMessageLength,
        AutomationId = "peerchat:input",
    };

    private readonly Button _send = new()
    {
        Text = PeerChatLabels.Send,
        MinimumWidthRequest = 96,
        VerticalOptions = LayoutOptions.End,
        AutomationId = "peerchat:send",
    };

    private readonly View _inputRow;

    private int _renderedCount = -1;

    public PeerChatPage(PeerChatPanel panel)
    {
        _panel = panel;

        Title = PeerChatLabels.Title;
        Shell.SetNavBarIsVisible(this, true);

        _scroll = new ScrollView { Content = _messages };
        _stateScroll = new ScrollView { Content = _stateArea, IsVisible = false };

        _accept.Clicked += (_, _) => _panel.Acknowledge();

        _send.Clicked += (_, _) => _ = SendAsync();
        _input.Completed += (_, _) => _ = SendAsync();

        var inputFrame = new Border
        {
            Style = AppResources.StyleOf("InputFrame"),
            Padding = new Thickness(12, 2),
            VerticalOptions = LayoutOptions.End,
            Content = _input,
        };

        var inputRow = new Grid { ColumnSpacing = 8 };
        inputRow.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        inputRow.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        inputRow.Add(inputFrame, 0);
        inputRow.Add(_send, 1);
        _inputRow = inputRow;

        _note = PersistentNote();

        // A bounded grid: the star row is the only part that grows, and what
        // does not fit in it scrolls (messages in _scroll, the notice and the
        // other states in _stateScroll). The pinned row 3 -- the input bar, or
        // the notice's button -- is outside both. The bottom padding keeps that
        // row above the floating SOS button (56 tall, 24 from the bottom), so
        // the button never covers the input, the Send button or "Разбирам".
        Content = new Grid
        {
            Padding = new Thickness(16, 12, 16, ScreenInsets.SosButtonFootprint + 8),
            RowSpacing = 12,
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto),
            },
            Children = { _note, _scroll, _stateScroll, _status, _inputRow, _accept },
        };

        Grid.SetRow(_note, 0);
        Grid.SetRow(_scroll, 1);
        Grid.SetRow(_stateScroll, 1);
        Grid.SetRow(_status, 2);
        Grid.SetRow(_inputRow, 3);
        Grid.SetRow(_accept, 3);

        _panel.Changed += OnPanelChanged;

        Render();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await _panel.OpenAsync();
    }

    protected override async void OnDisappearing()
    {
        base.OnDisappearing();

        await _panel.CloseAsync();
    }

    private void OnPanelChanged() => Dispatcher.Dispatch(Render);

    private async Task SendAsync()
    {
        var text = _input.Text;

        if (await _panel.SendAsync(text))
        {
            _input.Text = string.Empty;
        }
    }

    private void Render()
    {
        var state = _panel.State;
        var ready = state == PeerChatState.Ready;

        _scroll.IsVisible = ready;
        _inputRow.IsVisible = ready;
        _stateScroll.IsVisible = !ready;
        _accept.IsVisible = state == PeerChatState.Notice;

        // The notice says the same things, so the short note would only take
        // room from it.
        _note.IsVisible = state != PeerChatState.Notice;

        _status.IsVisible = !string.IsNullOrEmpty(_panel.Status) && state != PeerChatState.Failed;
        _status.Text = _panel.Status;
        _status.TextColor = AppResources.ColorOf("TextMuted");

        if (!ready)
        {
            _renderedCount = -1;
            RenderState(state);

            return;
        }

        RenderMessages();
    }

    private void RenderState(PeerChatState state)
    {
        _stateArea.Clear();

        switch (state)
        {
            case PeerChatState.Notice:
                _stateArea.Add(NoticeCard());
                break;

            case PeerChatState.NotAParent:
                _stateArea.Add(Muted(PeerChatLabels.NotAParent, "peerchat:not-a-parent"));
                break;

            case PeerChatState.Unavailable:
                _stateArea.Add(Muted(PeerChatLabels.Unavailable, "peerchat:unavailable"));
                break;

            case PeerChatState.Failed:
                _stateArea.Add(Muted(_panel.Status ?? PeerChatLabels.NoConnection, "peerchat:failed"));
                _stateArea.Add(new Button
                {
                    Text = PeerChatLabels.Retry,
                    AutomationId = "peerchat:retry",
                    Style = AppResources.StyleOf("SecondaryButton"),
                    Command = new Command(async () => await _panel.RetryAsync()),
                });
                break;

            default:
                _stateArea.Add(Muted(PeerChatLabels.Loading, "peerchat:loading"));
                break;
        }
    }

    private void RenderMessages()
    {
        var messages = _panel.Messages;

        // A poll that changed nothing must not rebuild the list and lose the
        // reader's place.
        var signature = messages.Count == 0 ? 0 : HashCode.Combine(messages.Count, messages[^1].Id, messages[0].Id);

        if (signature == _renderedCount)
        {
            return;
        }

        _renderedCount = signature;

        _messages.Clear();

        if (messages.Count == 0)
        {
            _messages.Add(Muted(PeerChatLabels.Empty, "peerchat:empty"));

            return;
        }

        foreach (var message in messages)
        {
            _messages.Add(MessageView(message));
        }

        Dispatcher.Dispatch(async () => await _scroll.ScrollToAsync(0, double.MaxValue, false));
    }

    private View MessageView(PeerChatMessage message)
    {
        var side = message.Mine ? LayoutOptions.End : LayoutOptions.Start;

        var header = new HorizontalStackLayout
        {
            Spacing = 8,
            HorizontalOptions = side,
            Children =
            {
                new Label
                {
                    Text = message.Mine ? PeerChatLabels.Mine : message.Pseudonym,
                    Style = AppResources.StyleOf("CaptionLabel"),
                    FontAttributes = FontAttributes.Bold,
                },
                new Label
                {
                    Text = message.CreatedAt.ToLocalTime().ToString("HH:mm"),
                    Style = AppResources.StyleOf("CaptionLabel"),
                },
            },
        };

        var bubble = new Border
        {
            Padding = new Thickness(14, 10),
            StrokeThickness = message.Mine ? 0 : 1,
            Stroke = new SolidColorBrush(AppResources.ColorOf("Border")),
            BackgroundColor = AppResources.ColorOf(message.Mine ? "Primary" : "Surface"),
            StrokeShape = new RoundRectangle
            {
                CornerRadius = message.Mine ? new CornerRadius(16, 16, 4, 16) : new CornerRadius(16, 16, 16, 4),
            },
            HorizontalOptions = side,
            MaximumWidthRequest = BubbleMaxWidth,

            // Plain text, drawn as text: no markup is interpreted.
            Content = new Label
            {
                Text = message.Text,
                TextType = TextType.Text,
                TextColor = AppResources.ColorOf(message.Mine ? "White" : "Text"),
                AutomationId = $"peerchat:text:{message.Id}",
            },
        };

        var column = new VerticalStackLayout { Spacing = 4, Children = { header, bubble } };

        if (!message.Mine)
        {
            column.Add(new Button
            {
                Text = PeerChatLabels.Report,
                AutomationId = $"peerchat:report:{message.Id}",
                Style = AppResources.StyleOf("TextButton"),
                MinimumHeightRequest = 44,
                HorizontalOptions = LayoutOptions.Start,
                Command = new Command(async () => await ConfirmReportAsync(message)),
            });
        }

        return column;
    }

    private async Task ConfirmReportAsync(PeerChatMessage message)
    {
        var confirmed = await DisplayAlertAsync(
            PeerChatLabels.ReportTitle,
            PeerChatLabels.ReportBody,
            PeerChatLabels.ReportAccept,
            PeerChatLabels.ReportCancel);

        if (confirmed)
        {
            await _panel.ReportAsync(message.Id);
        }
    }

    // Above the messages whatever else the screen is doing: not private, no
    // personal data, 112 for danger -- with a way to "Помощ сега".
    private static Border PersistentNote()
    {
        var help = new Button
        {
            Text = PeerChatLabels.HelpNowLink,
            AutomationId = "peerchat:help-now",
            Style = AppResources.StyleOf("SecondaryButton"),
            VerticalOptions = LayoutOptions.Center,
        };

        help.Clicked += (_, _) => _ = AppNavigator.GoAsync(AppRoutes.Sos);

        var row = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto),
            },
            ColumnSpacing = 12,
        };

        row.Add(
            new VerticalStackLayout
            {
                Spacing = 2,
                Children =
                {
                    new Label
                    {
                        Text = PeerChatLabels.PersistentNote,
                        AutomationId = "peerchat:note",
                        TextColor = AppResources.ColorOf("Text"),
                        FontSize = 13,
                    },
                    new Label
                    {
                        Text = PeerChatLabels.DangerLine,
                        AutomationId = "peerchat:danger",
                        TextColor = AppResources.ColorOf("Text"),
                        FontAttributes = FontAttributes.Bold,
                        FontSize = 13,
                    },
                },
            },
            0);
        row.Add(help, 1);

        return new Border
        {
            Style = AppResources.StyleOf("Card"),
            BackgroundColor = AppResources.ColorOf("PrimarySoft"),
            Padding = new Thickness(14, 10),
            Content = row,
        };
    }

    private Border NoticeCard()
    {
        var lines = new VerticalStackLayout
        {
            Spacing = 10,
            Children =
            {
                new Label
                {
                    Text = PeerChatLabels.NoticeTitle,
                    Style = AppResources.StyleOf("HeadingLabel"),
                    AutomationId = "peerchat:notice-title",
                },
            },
        };

        foreach (var line in _panel.NoticeLines)
        {
            lines.Add(new Label { Text = line, TextColor = AppResources.ColorOf("Text") });
        }

        return new Border
        {
            Style = AppResources.StyleOf("Card"),
            Padding = new Thickness(20, 16),
            Content = lines,
        };
    }

    private static Label Muted(string text, string automationId) => new()
    {
        Text = text,
        AutomationId = automationId,
        TextColor = AppResources.ColorOf("TextMuted"),
        HorizontalTextAlignment = TextAlignment.Center,
    };
}
