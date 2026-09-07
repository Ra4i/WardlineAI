using WardlineAI.Maui.Services.Chat;

namespace WardlineAI.Maui.Pages.Chat;

// The 24/7 companion chat. The page is deliberately thin, the same way
// DiaryPage is: what a reply says and which options follow it lives in the
// AI service's guided flow, reached through ChatService and, past that, the
// hub — this file renders whatever comes back and collects taps.
//
// One page, two personas — the same shape DashboardPage gives the three
// dashboards: the mode changes only the title and the small avatar header,
// never the mechanics of a turn. Which persona the AI service actually
// answers with is resolved server-side from the account's own mode
// (TASK-020's own requirement), not by anything this page sends — mode here
// is cosmetic, matching what the hub has already decided on its own.
//
// DOES NOT IMPLEMENT: the full emotion taxonomy (TASK-019) — this screen
// speaks to one person, in one voice, whichever persona that voice is.
public abstract class ChatPage : ContentPage
{
    private readonly ChatService _chat;

    private readonly VerticalStackLayout _messages = new() { Spacing = 12 };
    private readonly ScrollView _scroll;
    private readonly Entry _input = new() { Placeholder = ChatLabels.InputPlaceholder };
    private readonly Button _send = new() { Text = ChatLabels.Send };

    // The current turn's tappable options, rendered as their own row so the
    // next turn can remove exactly this and nothing else.
    private View? _optionsRow;
    private bool _busy;

    protected ChatPage(AppMode mode, ChatService chat)
    {
        _chat = chat;

        Title = ChatLabels.TitleFor(mode);

        _scroll = new ScrollView { Content = _messages };

        _send.Clicked += (_, _) => _ = SendFreeTextAsync();
        _input.Completed += (_, _) => _ = SendFreeTextAsync();

        var inputRow = new Grid { ColumnSpacing = 8 };
        inputRow.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        inputRow.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        inputRow.Add(_input, 0);
        inputRow.Add(_send, 1);

        var crisisBanner = CrisisBanner();

        Content = new Grid
        {
            // The generous bottom padding clears the floating SOS button
            // every screen carries — see CrisisBanner for why this screen
            // also puts a crisis-resources link in its own flow rather than
            // relying on that button alone.
            Padding = new Thickness(16, 16, 16, 112),
            RowSpacing = 12,
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto),
            },
            Children = { AvatarHeader(mode), crisisBanner, _scroll, inputRow },
        };

        Grid.SetRow(crisisBanner, 1);
        Grid.SetRow(_scroll, 2);
        Grid.SetRow(inputRow, 3);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await LoadConversationAsync();
    }

    // Loads whatever the caller's own conversation already holds, then reads
    // where the guided flow currently stands so the right options appear
    // beneath it. A conversation with no history yet has nothing stored to
    // show, so the flow's own opening line is rendered straight from that
    // second read instead — it is not persisted until the person actually
    // sends something.
    private async Task LoadConversationAsync()
    {
        _messages.Clear();
        ClearOptions();
        _messages.Add(new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Start });

        try
        {
            var history = await _chat.GetHistoryAsync();
            var current = await _chat.GetCurrentTurnAsync();

            _messages.Clear();

            if (history.Count == 0 && current.IsError)
            {
                _messages.Add(Muted(ChatLabels.HistoryFailed));
                AddRetry();
                await ScrollToEndAsync();

                return;
            }

            if (history.Count == 0)
            {
                _messages.Add(Muted(ChatLabels.EmptyHistory));

                if (!current.IsError && current.ReplyText is { } opening)
                {
                    _messages.Add(Bubble(ChatRoles.Assistant, opening));
                }
            }
            else
            {
                foreach (var message in history)
                {
                    _messages.Add(Bubble(message.Role, message.Content));
                }
            }

            if (current.IsError)
            {
                _messages.Add(Muted(ChatLabels.ReplyFailed));
            }
            else
            {
                ShowOptions(current.Options);
            }
        }
        catch (Exception)
        {
            _messages.Clear();
            _messages.Add(Muted(ChatLabels.HistoryFailed));
            AddRetry();
        }

        await ScrollToEndAsync();
    }

    private void AddRetry()
    {
        var retry = new Button { Text = ChatLabels.Retry, HorizontalOptions = LayoutOptions.Start };

        retry.Clicked += (_, _) => _ = LoadConversationAsync();

        _messages.Add(retry);
    }

    private async Task SendFreeTextAsync()
    {
        var text = _input.Text?.Trim();

        if (_busy || string.IsNullOrEmpty(text))
        {
            return;
        }

        _input.Text = string.Empty;

        await SendAsync(text, optionId: null);
    }

    private Task SendOptionAsync(ChatOption option) =>
        _busy ? Task.CompletedTask : SendAsync(option.Label, option.Id);

    // One turn: shows what the person said, asks the flow engine what comes
    // next, and shows its reply and the options that follow it. optionId is
    // set only for a tapped option — everything else about a free-text turn
    // and an option turn is handled identically from here on.
    private async Task SendAsync(string text, string? optionId)
    {
        _busy = true;
        _send.IsEnabled = false;
        _input.IsEnabled = false;
        ClearOptions();

        _messages.Add(Bubble(ChatRoles.User, text));
        await ScrollToEndAsync();

        var turn = await _chat.SendMessageAsync(text, optionId);

        if (turn.IsError || turn.ReplyText is not { } replyText)
        {
            _messages.Add(Muted(ChatLabels.ReplyFailed));
        }
        else
        {
            _messages.Add(Bubble(ChatRoles.Assistant, replyText));
            ShowOptions(turn.Options);
        }

        _busy = false;
        _send.IsEnabled = true;
        _input.IsEnabled = true;

        await ScrollToEndAsync();
    }

    private void ShowOptions(IReadOnlyList<ChatOption> options)
    {
        ClearOptions();

        if (options.Count == 0)
        {
            return;
        }

        var row = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };

        foreach (var option in options)
        {
            var button = new Button { Text = option.Label, Margin = new Thickness(0, 0, 8, 8) };

            button.Clicked += (_, _) => _ = SendOptionAsync(option);

            row.Children.Add(button);
        }

        _optionsRow = row;
        _messages.Add(row);
    }

    private void ClearOptions()
    {
        if (_optionsRow is null)
        {
            return;
        }

        _messages.Remove(_optionsRow);
        _optionsRow = null;
    }

    // ---- Layout helpers -----------------------------------------------------

    // A small, textual stand-in for an avatar: a glyph and the persona's own
    // name, above everything else on the screen. This app draws no custom
    // art elsewhere either, so a styled circle and a label are what "look
    // visibly different" means here — the tab title alone is easy to miss
    // once a conversation is already on screen.
    private static Border AvatarHeader(AppMode mode)
    {
        var glyph = new Label
        {
            Text = ChatLabels.AvatarGlyphFor(mode),
            FontSize = 20,
            VerticalOptions = LayoutOptions.Center,
        };

        var badge = new Border
        {
            WidthRequest = 36,
            HeightRequest = 36,
            Padding = 0,
            StrokeThickness = 0,
            Background = Color.FromArgb("#20808080"),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 18 },
            Content = glyph,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
        };

        var name = new Label
        {
            Text = ChatLabels.AvatarLabelFor(mode),
            FontAttributes = FontAttributes.Bold,
            VerticalOptions = LayoutOptions.Center,
        };

        return new Border
        {
            Padding = new Thickness(4, 0),
            StrokeThickness = 0,
            Background = Colors.Transparent,
            Content = new HorizontalStackLayout
            {
                Spacing = 8,
                Children = { badge, name },
            },
        };
    }

    // Visible on this screen's own flow, not only through the floating SOS
    // button every screen already carries — see ChatLabels.CrisisPrompt for
    // why: this is exactly where someone in acute distress may be typing,
    // and the path out should not depend on remembering a button exists
    // elsewhere on the screen.
    private static Border CrisisBanner()
    {
        var action = new Button { Text = ChatLabels.CrisisAction, HorizontalOptions = LayoutOptions.Start };

        action.Clicked += (_, _) => _ = AppNavigator.GoAsync(AppRoutes.Sos);

        return new Border
        {
            Padding = 12,
            StrokeThickness = 1,
            Stroke = Color.FromArgb("#40808080"),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            Content = new VerticalStackLayout
            {
                Spacing = 6,
                Children = { Muted(ChatLabels.CrisisPrompt), action },
            },
        };
    }

    private static Border Bubble(string role, string text)
    {
        var label = new Label { Text = text };

        return BubbleContainer(role, label);
    }

    private static Border BubbleContainer(string role, View content)
    {
        var isUser = role == ChatRoles.User;

        if (isUser && content is Label label)
        {
            label.TextColor = Colors.White;
        }

        return new Border
        {
            Padding = 12,
            StrokeThickness = 0,

            // The app's own accent for the user's own words; a neutral tint
            // for the companion's, so the two are told apart at a glance
            // without needing a name label on every bubble.
            Background = isUser ? Color.FromArgb("#512BD4") : Color.FromArgb("#20808080"),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            HorizontalOptions = isUser ? LayoutOptions.End : LayoutOptions.Start,
            MaximumWidthRequest = 320,
            Content = content,
        };
    }

    private async Task ScrollToEndAsync()
    {
        if (_messages.Count == 0)
        {
            return;
        }

        await _scroll.ScrollToAsync((Element)_messages[^1], ScrollToPosition.End, animated: false);
    }

    private static Label Muted(string text) =>
        new() { Text = text, FontSize = 13, Opacity = 0.7 };
}

public sealed class ProblemChatPage(ChatService chat) : ChatPage(AppMode.Problem, chat);

public sealed class ParentChatPage(ChatService chat) : ChatPage(AppMode.Parent, chat);
