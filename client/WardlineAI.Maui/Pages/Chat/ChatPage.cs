using System.Diagnostics;
using System.Text;
using Microsoft.Maui.Controls.Shapes;
using WardlineAI.Maui.Controls;

namespace WardlineAI.Maui.Pages.Chat;

public abstract class ChatPage : ContentPage
{
    private const double BubbleMaxWidth = 320;

    private readonly ChatService _chat;

    private readonly VerticalStackLayout _messages = new() { Spacing = 12 };
    private readonly ScrollView _scroll;
    private readonly Editor _input = new BorderlessEditor()
    {
        Placeholder = ChatLabels.InputPlaceholder,
        AutoSize = EditorAutoSizeOption.TextChanges,
        MaximumHeightRequest = 120,
        BackgroundColor = Colors.Transparent,
    };

    private readonly Button _send = new()
    {
        Text = ChatLabels.Send,
        MinimumWidthRequest = 96,
        VerticalOptions = LayoutOptions.End,
    };

    private readonly View _header;
    private View? _emptyNote;

    private bool _busy;

    protected ChatPage(AppMode mode, ChatService chat)
    {
        _chat = chat;

        Title = ChatLabels.TitleFor(mode);

        _scroll = new ScrollView { Content = _messages };

        _send.Clicked += (_, _) => _ = SendFreeTextAsync();
        _input.Completed += (_, _) => _ = SendFreeTextAsync();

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

        var newConversation = new Button
        {
            Text = ChatLabels.NewConversation,
            Style = AppResources.StyleOf("SecondaryButton"),
            VerticalOptions = LayoutOptions.Start,
        };
        newConversation.Clicked += (_, _) => _ = ConfirmNewConversationAsync();

        _header = PersonaHeader(mode, newConversation);
        var crisisBanner = CrisisBanner();

        Content = new Grid
        {
            Padding = new Thickness(16, 12, 16, 96),
            RowSpacing = 12,
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto),
            },
            Children = { _header, crisisBanner, _scroll, inputRow },
        };

        Grid.SetRow(crisisBanner, 1);
        Grid.SetRow(_scroll, 2);
        Grid.SetRow(inputRow, 3);
    }

    // With the keyboard open the window is short: drop the persona header to leave room
    // for the conversation. The crisis banner and the input bar always stay.
    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);

        if (height > 0)
        {
            _header.IsVisible = height >= 560;
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await LoadConversationAsync();
    }

    // Both catches below used to swallow the exception, so a chat that would
    // not load left nothing anywhere: no server log line, because some of
    // these failures never reach the network, and nothing in logcat either.
    //
    // The type and the message only. Never the user's message, a token or a
    // reply: Debug.WriteLine goes to logcat, which is readable by anything
    // with the device plugged in. It is [Conditional("DEBUG")], so Release
    // builds do not even call it.
    private static void LogFailure(string what, Exception exception)
    {
        Debug.WriteLine($"[WardlineAI.Chat] {what} failed: {exception.GetType().FullName}: {exception.Message}");

        for (var inner = exception.InnerException; inner is not null; inner = inner.InnerException)
        {
            Debug.WriteLine($"[WardlineAI.Chat]   inner: {inner.GetType().FullName}: {inner.Message}");
        }
    }

    private async Task LoadConversationAsync()
    {
        _messages.Clear();
        _messages.Add(StatusRow(ChatLabels.Loading));

        try
        {
            var history = await _chat.GetHistoryAsync();

            _messages.Clear();

            if (history.Count == 0)
            {
                _emptyNote = new Label
                {
                    Text = ChatLabels.EmptyHistory,
                    TextColor = AppResources.ColorOf("TextMuted"),
                    HorizontalTextAlignment = TextAlignment.Center,
                };
                _messages.Add(_emptyNote);
            }
            else
            {
                foreach (var message in history)
                {
                    _messages.Add(MessageView(message.Role, message.Content, message.CreatedAt));
                }
            }
        }
        catch (Exception exception)
        {
            LogFailure("loading the conversation", exception);

            _messages.Clear();
            _messages.Add(ErrorCard(ChatLabels.HistoryFailed, () => _ = LoadConversationAsync()));
        }

        await ScrollToEndAsync();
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

    private async Task SendAsync(string text, bool addUserBubble = true)
    {
        _busy = true;
        _send.IsEnabled = false;
        _input.IsEnabled = false;

        if (_emptyNote is not null)
        {
            _messages.Remove(_emptyNote);
            _emptyNote = null;
        }

        if (addUserBubble)
        {
            _messages.Add(MessageView(ChatRoles.User, text, DateTimeOffset.Now));
        }

        var typing = TypingBubble();
        _messages.Add(typing);
        await ScrollToEndAsync();

        var reply = new StringBuilder();
        VerticalStackLayout? replyHost = null;
        Label? replyLabel = null;

        var turn = await _chat.SendMessageAsync(text, delta =>
        {
            reply.Append(delta);

            if (replyHost is null)
            {
                _messages.Remove(typing);

                replyLabel = new Label { TextColor = AppResources.ColorOf("Text") };
                replyHost = new VerticalStackLayout
                {
                    HorizontalOptions = LayoutOptions.Start,
                    Children = { Bubble(ChatRoles.Assistant, replyLabel) },
                };
                _messages.Add(replyHost);
            }

            replyLabel!.Text = reply.ToString();
            _ = ScrollToEndAsync();
        });

        _messages.Remove(typing);

        if (turn.IsError || replyHost is null)
        {
            if (replyHost is not null)
            {
                _messages.Remove(replyHost);
            }

            _messages.Add(ErrorCard(ChatLabels.ReplyFailed, () => _ = RetrySendAsync(text)));
        }
        else
        {
            // Redraw the finished reply so a crisis pointer becomes its own card.
            var at = _messages.IndexOf(replyHost);

            _messages.Remove(replyHost);
            _messages.Insert(at, MessageView(ChatRoles.Assistant, reply.ToString(), DateTimeOffset.Now));
        }

        _busy = false;
        _send.IsEnabled = true;
        _input.IsEnabled = true;

        await ScrollToEndAsync();
    }

    private async Task ConfirmNewConversationAsync()
    {
        if (_busy)
        {
            return;
        }

        var confirmed = await DisplayAlertAsync(
            ChatLabels.NewConversationTitle,
            ChatLabels.NewConversationMessage,
            ChatLabels.NewConversationAccept,
            ChatLabels.NewConversationCancel);

        if (!confirmed)
        {
            return;
        }

        try
        {
            await _chat.StartNewConversationAsync();
        }
        catch (Exception exception)
        {
            LogFailure("starting a new conversation", exception);

            await DisplayAlertAsync(ChatLabels.NewConversation, ChatLabels.NewConversationFailed, ChatLabels.NewConversationCancel);
            return;
        }

        await LoadConversationAsync();
    }

    private async Task RetrySendAsync(string text)
    {
        if (_busy)
        {
            return;
        }

        // The failed attempt keeps its user bubble; only the error card goes.
        var card = _messages.LastOrDefault();

        if (card is not null)
        {
            _messages.Remove(card);
        }

        await SendAsync(text, addUserBubble: false);
    }

    private static View PersonaHeader(AppMode mode, Button newConversation)
    {
        var badge = new Border
        {
            WidthRequest = 44,
            HeightRequest = 44,
            Padding = 0,
            StrokeThickness = 0,
            BackgroundColor = AppResources.ColorOf("PrimarySoft"),
            StrokeShape = new RoundRectangle { CornerRadius = 22 },
            VerticalOptions = LayoutOptions.Start,
            Content = new Image
            {
                Source = mode == AppMode.Parent ? "mode_parent" : "mode_problem",
                WidthRequest = 28,
                HeightRequest = 28,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
            },
        };

        var text = new VerticalStackLayout
        {
            Spacing = 2,
            Children =
            {
                new Label
                {
                    Text = ChatLabels.AvatarLabelFor(mode),
                    Style = AppResources.StyleOf("HeadingLabel"),
                },
                new Label
                {
                    Text = ChatLabels.AutomatedReminder,
                    Style = AppResources.StyleOf("CaptionLabel"),
                },
            },
        };

        var row = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto),
            },
            ColumnSpacing = 12,
        };

        row.Add(badge, 0);
        row.Add(text, 1);
        row.Add(newConversation, 2);

        return row;
    }

    // Always on screen, above the conversation, so help is one tap away at any point.
    // A compact tappable row, to leave room for the conversation when the keyboard is up.
    private static Border CrisisBanner()
    {
        var row = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto),
            },
            ColumnSpacing = 12,
            MinimumHeightRequest = 48,
        };

        row.Add(
            new VerticalStackLayout
            {
                VerticalOptions = LayoutOptions.Center,
                Children =
                {
                    new Label { Text = ChatLabels.CrisisPrompt, Style = AppResources.StyleOf("CaptionLabel") },
                    new Label
                    {
                        Text = ChatLabels.CrisisAction,
                        Style = AppResources.StyleOf("HeadingLabel"),
                        TextColor = AppResources.ColorOf("PrimaryDark"),
                    },
                },
            },
            0);
        row.Add(
            new Image
            {
                Source = "chevron_right",
                WidthRequest = 20,
                HeightRequest = 20,
                VerticalOptions = LayoutOptions.Center,
            },
            1);

        var banner = new Border
        {
            Style = AppResources.StyleOf("Card"),
            AutomationId = "chat:crisis-banner",
            BackgroundColor = AppResources.ColorOf("PrimarySoft"),
            Padding = new Thickness(16, 8),
            Content = row,
        };

        SemanticProperties.SetDescription(banner, $"{ChatLabels.CrisisPrompt} {ChatLabels.CrisisAction}");

        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => _ = AppNavigator.GoAsync(AppRoutes.Sos);
        banner.GestureRecognizers.Add(tap);

        return banner;
    }

    private static View MessageView(string role, string content, DateTimeOffset at)
    {
        var isUser = role == ChatRoles.User;
        var side = isUser ? LayoutOptions.End : LayoutOptions.Start;

        var column = new VerticalStackLayout { Spacing = 4, HorizontalOptions = side };

        var (body, pointer) = isUser ? (content, null) : ChatMessageParts.Split(content);

        if (!string.IsNullOrEmpty(body))
        {
            column.Add(Bubble(role, new Label
            {
                Text = body,
                TextColor = AppResources.ColorOf(isUser ? "White" : "Text"),
            }));
        }

        if (pointer is not null)
        {
            column.Add(CrisisCard(pointer));
        }

        column.Add(new Label
        {
            Text = at.ToLocalTime().ToString("HH:mm"),
            Style = AppResources.StyleOf("CaptionLabel"),
            HorizontalOptions = side,
        });

        return column;
    }

    private static Border Bubble(string role, View content)
    {
        var isUser = role == ChatRoles.User;

        return new Border
        {
            Padding = new Thickness(14, 10),
            StrokeThickness = isUser ? 0 : 1,
            Stroke = new SolidColorBrush(AppResources.ColorOf("Border")),
            BackgroundColor = AppResources.ColorOf(isUser ? "Primary" : "Surface"),
            StrokeShape = new RoundRectangle
            {
                CornerRadius = isUser ? new CornerRadius(16, 16, 4, 16) : new CornerRadius(16, 16, 16, 4),
            },
            HorizontalOptions = isUser ? LayoutOptions.End : LayoutOptions.Start,
            MaximumWidthRequest = BubbleMaxWidth,
            Content = content,
        };
    }

    // The backend's crisis pointer, set apart from ordinary replies, with the same route as the banner.
    private static Border CrisisCard(string pointer)
    {
        var action = new Button
        {
            Text = ChatLabels.CrisisAction,
            AutomationId = "chat:crisis-card-action",
            Style = AppResources.StyleOf("SecondaryButton"),
            HorizontalOptions = LayoutOptions.Start,
        };

        action.Clicked += (_, _) => _ = AppNavigator.GoAsync(AppRoutes.Sos);

        return new Border
        {
            Style = AppResources.StyleOf("Card"),
            BackgroundColor = AppResources.ColorOf("PrimarySoft"),
            Stroke = new SolidColorBrush(AppResources.ColorOf("Primary")),
            StrokeThickness = 1.5,
            HorizontalOptions = LayoutOptions.Start,
            MaximumWidthRequest = BubbleMaxWidth,
            Content = new VerticalStackLayout
            {
                Spacing = 12,
                Children =
                {
                    new Label { Text = pointer, TextColor = AppResources.ColorOf("Text") },
                    action,
                },
            },
        };
    }

    private static Border TypingBubble() =>
        Bubble(ChatRoles.Assistant, StatusRow(ChatLabels.Typing));

    private static HorizontalStackLayout StatusRow(string text) =>
        new()
        {
            Spacing = 8,
            Children =
            {
                new ActivityIndicator
                {
                    IsRunning = true,
                    WidthRequest = 20,
                    HeightRequest = 20,
                    VerticalOptions = LayoutOptions.Center,
                },
                new Label
                {
                    Text = text,
                    TextColor = AppResources.ColorOf("TextMuted"),
                    VerticalOptions = LayoutOptions.Center,
                },
            },
        };

    private static Border ErrorCard(string message, Action retry)
    {
        var button = new Button
        {
            Text = ChatLabels.Retry,
            AutomationId = "chat:retry",
            HorizontalOptions = LayoutOptions.Start,
        };

        button.Clicked += (_, _) => retry();

        return new Border
        {
            Style = AppResources.StyleOf("Card"),
            Content = new VerticalStackLayout
            {
                Spacing = 12,
                Children =
                {
                    new Label { Text = message, TextColor = AppResources.ColorOf("Text") },
                    button,
                },
            },
        };
    }

    private async Task ScrollToEndAsync()
    {
        if (_messages.Count == 0)
        {
            return;
        }

        // Let the new bubble be measured first, then go to the very bottom, timestamp included.
        await Task.Delay(50);
        await _scroll.ScrollToAsync(0, _scroll.ContentSize.Height, animated: false);
    }
}

public sealed class ProblemChatPage(ChatService chat) : ChatPage(AppMode.Problem, chat);

public sealed class ParentChatPage(ChatService chat) : ChatPage(AppMode.Parent, chat);
