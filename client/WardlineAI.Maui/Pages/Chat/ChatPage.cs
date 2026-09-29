using System.Text;

namespace WardlineAI.Maui.Pages.Chat;

// The 24/7 companion chat. The page is deliberately thin: what a reply says
// lives in the backend's own dialogue engine, reached through ChatService
// and, past that, the hub — this file renders whatever comes back and
// collects what the person types. Free text only — there is no guided,
// button-driven flow: the backend answers from a curated reply bank chosen
// by an emotion classifier (TASK-034), not a decision tree with fixed next
// steps to offer.
//
// One page, two personas — the same shape DashboardPage gives the three
// dashboards: the mode changes only the title and the small avatar header,
// never the mechanics of a turn. Which persona the backend actually answers
// with is resolved server-side from the account's own mode (TASK-020's own
// requirement), not by anything this page sends — mode here is cosmetic,
// matching what the hub has already decided on its own.
public abstract class ChatPage : ContentPage
{
    private readonly ChatService _chat;

    private readonly VerticalStackLayout _messages = new() { Spacing = 12 };
    private readonly ScrollView _scroll;
    private readonly Entry _input = new() { Placeholder = ChatLabels.InputPlaceholder };
    private readonly Button _send = new() { Text = ChatLabels.Send };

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

    // Loads whatever the caller's own conversation already holds, oldest
    // first. A conversation with no history yet shows the empty-state
    // message rather than any kind of opening line — the dialogue engine
    // only ever answers something the person sent, it does not speak first.
    private async Task LoadConversationAsync()
    {
        _messages.Clear();
        _messages.Add(new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Start });

        try
        {
            var history = await _chat.GetHistoryAsync();

            _messages.Clear();

            if (history.Count == 0)
            {
                _messages.Add(Muted(ChatLabels.EmptyHistory));
            }
            else
            {
                foreach (var message in history)
                {
                    _messages.Add(Bubble(message.Role, message.Content));
                }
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

        await SendAsync(text);
    }

    // One turn: shows what the person said, then streams the reply into its
    // own bubble as it arrives — created on the first chunk, appended to on
    // every one after, the same word-by-word effect the backend's dialogue
    // engine produces server-side. A turn that fails outright, or that never
    // started actually being answered, shows the calm ReplyFailed message
    // instead of a bubble with nothing in it.
    private async Task SendAsync(string text)
    {
        _busy = true;
        _send.IsEnabled = false;
        _input.IsEnabled = false;

        _messages.Add(Bubble(ChatRoles.User, text));
        await ScrollToEndAsync();

        var reply = new StringBuilder();
        Border? replyBubble = null;
        Label? replyLabel = null;

        var turn = await _chat.SendMessageAsync(text, delta =>
        {
            reply.Append(delta);

            if (replyBubble is null)
            {
                replyLabel = new Label();
                replyBubble = BubbleContainer(ChatRoles.Assistant, replyLabel);
                _messages.Add(replyBubble);
            }

            replyLabel!.Text = reply.ToString();
            _ = ScrollToEndAsync();
        });

        if (turn.IsError || replyBubble is null)
        {
            if (replyBubble is not null)
            {
                _messages.Remove(replyBubble);
            }

            _messages.Add(Muted(ChatLabels.ReplyFailed));
        }

        _busy = false;
        _send.IsEnabled = true;
        _input.IsEnabled = true;

        await ScrollToEndAsync();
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
