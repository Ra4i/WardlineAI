using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using WardlineAI.Maui.Services.PeerChat;

namespace WardlineAI.Maui.Tests;

// The app's half of the parents' chat: which dashboard shows the card, the
// one-time notice, polling that stops with the screen, and what each refusal
// from the server says. The server's half (who may read and write) is in the
// API's tests; the screen itself cannot be run without a device.
public class PeerChatTests
{
    // --- the dashboards ---------------------------------------------------------

    [Fact]
    public void The_parent_dashboard_has_the_peer_chat_card_with_its_route()
    {
        var card = Assert.Single(
            new DashboardPresenter(AppMode.Parent).Cards, card => card.Title == "Чат за взаимопомощ");

        Assert.Equal(AppRoutes.PeerChat, card.ActionRoute);
        Assert.Equal("Отвори", card.ActionLabel);
        Assert.True(card.HasAction);
        Assert.Equal(PeerChatLabels.CardLine, card.Value);
    }

    [Theory]
    [InlineData(AppMode.Problem)]
    [InlineData(AppMode.Friend)]
    public void The_peer_chat_card_is_on_no_other_dashboard(AppMode mode)
    {
        Assert.DoesNotContain(
            new DashboardPresenter(mode).Cards,
            card => card.ActionRoute == AppRoutes.PeerChat || card.Title == PeerChatLabels.Title);
    }

    [Fact]
    public void The_trusted_contact_card_is_gone_from_the_parent_dashboard()
    {
        var cards = new DashboardPresenter(AppMode.Parent).Cards;

        Assert.DoesNotContain(cards, card => card.Title == "Доверен контакт");
        Assert.DoesNotContain(cards, card => card.ActionRoute == AppRoutes.TrustedContacts);
    }

    // The card never was on these two, so there is nothing to have moved: this
    // pins exactly what they held before, so a change to them shows.
    [Fact]
    public void The_other_dashboards_are_unchanged()
    {
        Assert.Equal(
            ["Чат", "Серия дни", "Прогноза за риск", "Оценка на риска", "Следваща стъпка", "Последна значка",
             "Обучение", "Дневник", "Режим", "SOS"],
            new DashboardPresenter(AppMode.Problem).Cards.Select(card => card.Title));

        Assert.Equal(
            ["Режим", "Как да помогна на приятел", "Обучение", "Разговор за подкрепа"],
            new DashboardPresenter(AppMode.Friend).Cards.Select(card => card.Title));

        Assert.All(
            new[] { AppMode.Problem, AppMode.Friend },
            mode => Assert.DoesNotContain(
                new DashboardPresenter(mode).Cards, card => card.ActionRoute == AppRoutes.TrustedContacts));
    }

    [Fact]
    public void The_card_is_hidden_when_the_server_has_the_chat_off_and_back_when_it_is_on()
    {
        var presenter = new DashboardPresenter(AppMode.Parent);

        presenter.ApplyPeerChatAvailability(false);

        Assert.DoesNotContain(presenter.Cards, card => card.Title == PeerChatLabels.Title);
        Assert.DoesNotContain(presenter.DisplayOrder, card => card.Title == PeerChatLabels.Title);
        Assert.Equal(["Асистент за родители", "Помощ сега", "Режим"], presenter.DisplayOrder.Select(card => card.Title));

        presenter.ApplyPeerChatAvailability(true);

        Assert.Contains(presenter.DisplayOrder, card => card.Title == PeerChatLabels.Title);
    }

    [Fact]
    public void The_card_survives_a_loading_and_a_failed_load()
    {
        var presenter = new DashboardPresenter(AppMode.Parent);

        presenter.Loading();
        presenter.Failed();

        var card = Assert.Single(presenter.Cards, card => card.Title == PeerChatLabels.Title);

        Assert.Equal(CardState.Loaded, card.State);
        Assert.Equal(PeerChatLabels.CardLine, card.Value);
    }

    [Fact]
    public void Help_now_says_something_useful_instead_of_no_data_yet()
    {
        var presenter = new DashboardPresenter(AppMode.Parent);

        foreach (var stage in new Action[] { () => { }, presenter.Loading, presenter.Failed })
        {
            stage();

            var card = Assert.Single(presenter.Cards, card => card.Title == "Помощ сега");

            Assert.Equal(CardState.Loaded, card.State);
            Assert.Equal(DashboardPresenter.HelpNowLine, card.Value);
            Assert.NotEqual(DashboardCard.NoDataYet, card.Value);
            Assert.Contains("112", card.Value);
            Assert.Contains(card.Value!, c => c is >= 'Ѐ' and <= 'ӿ');
        }
    }

    [Fact]
    public void The_parent_dashboard_still_leads_with_the_assistant()
    {
        var presenter = new DashboardPresenter(AppMode.Parent);

        Assert.Equal("Асистент за родители", presenter.DisplayOrder[0].Title);
        Assert.Same(presenter.Primary, presenter.DisplayOrder[0]);
    }

    // --- the way to trusted contacts without the card ------------------------------

    [Fact]
    public void Trusted_contacts_are_still_a_known_route_and_help_now_and_settings_lead_to_them()
    {
        Assert.True(AppRoutes.IsKnown(AppRoutes.TrustedContacts));
        Assert.True(AppRoutes.IsKnown(AppRoutes.PeerChat));
        Assert.Contains(AppRoutes.PeerChat, AppRoutes.Detail);

        var pages = PageSource("Safety", "SosPage.cs");

        Assert.Contains("AppRoutes.TrustedContacts", pages, StringComparison.Ordinal);
        Assert.Contains("SafetyLabels.AddContact", pages, StringComparison.Ordinal);
        Assert.Contains("SafetyLabels.ManageContacts", pages, StringComparison.Ordinal);

        var settingsXaml = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "PageSources", "Preferences", "SettingsPage.xaml"));
        var settingsCode = PageSource("Preferences", "SettingsPage.xaml.cs");

        Assert.Contains("SettingsLabels.TrustedContacts", settingsXaml, StringComparison.Ordinal);
        Assert.Contains("OnTrustedContactsClicked", settingsXaml, StringComparison.Ordinal);
        Assert.Contains("AppRoutes.TrustedContacts", settingsCode, StringComparison.Ordinal);
    }

    // --- not hidden behind the SOS button ---------------------------------------------

    [Fact]
    public void The_inset_is_more_than_the_button_covers_and_matches_the_button_in_app_xaml()
    {
        var xaml = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "App.xaml"));
        var template = xaml[xaml.IndexOf("SosOverlayTemplate", StringComparison.Ordinal)..];

        var height = double.Parse(Regex.Match(template, @"HeightRequest=""(\d+)""").Groups[1].Value);
        var margin = Regex.Match(template, @"Margin=""(\d+),(\d+),(\d+),(\d+)""").Groups;

        Assert.Equal(ScreenInsets.SosButtonHeight, height);
        Assert.Equal(ScreenInsets.SosButtonBottomMargin, double.Parse(margin[4].Value));
        Assert.True(ScreenInsets.SosBottom > ScreenInsets.SosButtonFootprint);
    }

    [Fact]
    public void Every_scrolling_page_leaves_room_under_its_last_item_for_the_sos_button()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "PageSources");
        var files = Directory.GetFiles(root, "*.*", SearchOption.AllDirectories)
            .Where(file => file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".xaml", StringComparison.Ordinal))
            .ToList();

        var scrolling = files
            .Where(file => File.ReadAllText(file).Contains("ScrollView", StringComparison.Ordinal))
            .ToList();

        Assert.True(scrolling.Count >= 15, $"Only {scrolling.Count} scrolling pages found; the sources were not copied.");

        var short_ = scrolling
            .Where(file => !LeavesRoomForSos(File.ReadAllText(file)))
            .Select(file => Path.GetRelativePath(root, file))
            .ToList();

        Assert.True(short_.Count == 0, "No room under the last item for the SOS button: " + string.Join(", ", short_));
    }

    [Fact]
    public void The_dashboard_and_the_peer_chat_page_use_the_shared_inset()
    {
        Assert.Contains("ScreenInsets.SosBottom", PageSource("Dashboard", "DashboardPage.cs"), StringComparison.Ordinal);
        Assert.Contains("ScreenInsets.", PageSource("PeerChat", "PeerChatPage.cs"), StringComparison.Ordinal);
    }

    private static bool LeavesRoomForSos(string source)
    {
        if (source.Contains("ScreenInsets.", StringComparison.Ordinal)
            || source.Contains("SosClearance", StringComparison.Ordinal))
        {
            return true;
        }

        var bottoms = Regex.Matches(source, @"Thickness\(\s*[\d.]+\s*,\s*[\d.]+\s*,\s*[\d.]+\s*,\s*([\d.]+)\s*\)")
            .Select(match => match.Groups[1].Value)
            .Concat(Regex.Matches(source, @"Padding=""[\d.]+,[\d.]+,[\d.]+,([\d.]+)""").Select(match => match.Groups[1].Value));

        return bottoms.Any(value => double.Parse(value, System.Globalization.CultureInfo.InvariantCulture)
            >= ScreenInsets.SosButtonFootprint + 16);
    }

    private static string PageSource(string folder, string file) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "PageSources", folder, file));

    // --- the one-time notice -----------------------------------------------------------

    [Fact]
    public async Task The_first_open_shows_the_notice_and_loads_nothing_until_it_is_acknowledged()
    {
        var api = new FakePeerChatApi();
        var (panel, delay, notice) = Panel(api, acknowledged: false);

        await panel.OpenAsync();

        Assert.Equal(PeerChatState.Notice, panel.State);
        Assert.False(panel.IsPolling);
        Assert.Equal(0, api.MessageReads);
        Assert.False(notice.HasAcknowledged);

        panel.Acknowledge();
        await delay.WaitAsync();

        Assert.True(notice.HasAcknowledged);
        Assert.Equal(PeerChatState.Ready, panel.State);
        Assert.Equal(1, api.MessageReads);

        await panel.CloseAsync();
    }

    [Fact]
    public async Task Once_acknowledged_the_notice_is_not_shown_again()
    {
        var api = new FakePeerChatApi();
        var notice = new FakeNoticeStore(acknowledged: false);

        var (first, firstDelay, _) = Panel(api, notice);
        await first.OpenAsync();
        first.Acknowledge();
        await firstDelay.WaitAsync();
        await first.CloseAsync();

        // A new visit (a new page, a new panel) on the same device.
        var (second, secondDelay, _) = Panel(api, notice);
        await second.OpenAsync();
        await secondDelay.WaitAsync();

        Assert.Equal(PeerChatState.Ready, second.State);

        await second.CloseAsync();
    }

    [Fact]
    public async Task The_acknowledgement_is_its_own_flag_not_the_disclaimer_or_the_contacts_consent()
    {
        var api = new FakePeerChatApi();
        var disclaimer = new FakeDisclaimerConsentStore(accepted: true);
        var contacts = new FakeConsent { HasConsented = true };
        var (panel, _, notice) = Panel(api, acknowledged: false);

        await panel.OpenAsync();

        // Both of the others are given, and the notice is still asked.
        Assert.True(disclaimer.HasAccepted);
        Assert.True(contacts.HasConsented);
        Assert.Equal(PeerChatState.Notice, panel.State);
        Assert.False(notice.HasAcknowledged);
    }

    [Fact]
    public async Task The_notice_says_who_reads_it_that_it_is_not_private_and_how_long_it_is_kept()
    {
        var api = new FakePeerChatApi { RetentionDays = 7 };
        var (panel, _, _) = Panel(api, acknowledged: false);

        await panel.OpenAsync();

        var text = string.Join(" ", panel.NoticeLines);

        Assert.Contains("другите родители", text);
        Assert.Contains("не са лични", text);
        Assert.Contains("лични данни", text);
        Assert.Contains("псевдоним", text);
        Assert.Contains("Не проверяваме", text);
        Assert.Contains("след 7 дни", text);
        Assert.Contains("докладваш", text);
        Assert.Contains("112", text);
        Assert.Contains("не се следи", text);
        Assert.DoesNotContain("следим", text);
    }

    [Fact]
    public void The_persistent_note_and_notice_never_claim_to_be_monitored_or_private()
    {
        var all = string.Join(
            " ",
            PeerChatLabels.PersistentNote,
            PeerChatLabels.DangerLine,
            string.Join(" ", PeerChatLabels.NoticeLines(14)));

        Assert.Contains("не са лични", all);
        Assert.Contains("112", all);
        Assert.DoesNotContain("следим", all);
        Assert.DoesNotContain("модерира", all);
    }

    [Fact]
    public async Task The_notice_is_short_enough_to_read_at_a_glance()
    {
        var api = new FakePeerChatApi();
        var (panel, _, _) = Panel(api, acknowledged: false);

        await panel.OpenAsync();

        Assert.True(panel.NoticeLines.Count <= 5);
        Assert.True(string.Join(" ", panel.NoticeLines).Length < 520);
    }

    // --- the layout of the page --------------------------------------------------
    //
    // The bug on the phone: the notice's button was inside a stack that was not
    // in any ScrollView, so a notice taller than the screen could not scroll and
    // its button ended up under the tab bar. A page cannot be drawn without a
    // device, so these tests read the page's own structure -- which view is in
    // which row, what is inside the ScrollView -- and fail if the button goes
    // back into the scrolling content or the rows stop being bounded.

    private static string Page() => PageSource("PeerChat", "PeerChatPage.cs");

    private static string Block(string source, string startMarker)
    {
        var start = source.IndexOf(startMarker, StringComparison.Ordinal);

        Assert.True(start >= 0, $"{startMarker} not found");

        var open = source.IndexOf('{', start);
        var depth = 0;

        for (var index = open; index < source.Length; index++)
        {
            depth += source[index] switch { '{' => 1, '}' => -1, _ => 0 };

            if (depth == 0)
            {
                return source[open..(index + 1)];
            }
        }

        throw new InvalidOperationException("Unbalanced braces after " + startMarker);
    }

    private static List<string> RowKinds(string grid) =>
        [.. Regex.Matches(grid, @"new RowDefinition\(GridLength\.(\w+)\)").Select(match => match.Groups[1].Value)];

    [Fact]
    public void The_pages_grid_has_exactly_one_star_row_and_the_rest_auto()
    {
        var grid = Block(Page(), "Content = new Grid");

        var rows = RowKinds(grid);

        Assert.Equal(["Auto", "Star", "Auto", "Auto"], rows);
    }

    [Fact]
    public void The_notice_and_the_other_states_scroll_in_the_star_row()
    {
        var source = Page();

        Assert.Matches(@"_stateScroll\s*=\s*new ScrollView\s*\{\s*Content\s*=\s*_stateArea", source);

        var rows = RowKinds(Block(source, "Content = new Grid"));
        var children = Block(Block(source, "Content = new Grid"), "Children =");

        Assert.Equal("Star", rows[1]);
        Assert.Contains("Grid.SetRow(_stateScroll, 1);", source, StringComparison.Ordinal);
        Assert.Contains("Grid.SetRow(_scroll, 1);", source, StringComparison.Ordinal);

        // The scroll views are the grid's children; the bare stack is not, so
        // nothing can sit in the star row without a ScrollView around it.
        Assert.Contains("_stateScroll", children, StringComparison.Ordinal);
        Assert.Contains("_scroll", children, StringComparison.Ordinal);
        Assert.DoesNotContain("_stateArea", children, StringComparison.Ordinal);
        Assert.DoesNotContain("_messages", children, StringComparison.Ordinal);
    }

    [Fact]
    public void The_notice_button_is_pinned_in_an_auto_row_and_not_inside_the_scrolling_content()
    {
        var source = Page();
        var rows = RowKinds(Block(source, "Content = new Grid"));

        Assert.Equal("Auto", rows[3]);
        Assert.Contains("Grid.SetRow(_accept, 3);", source, StringComparison.Ordinal);
        Assert.Contains("Grid.SetRow(_inputRow, 3);", source, StringComparison.Ordinal);
        Assert.Contains("_accept", Block(Block(source, "Content = new Grid"), "Children ="), StringComparison.Ordinal);

        // Nothing that is added to the scrolling stack is a button for the notice.
        Assert.DoesNotContain("_stateArea.Add(_accept", source, StringComparison.Ordinal);
        Assert.DoesNotContain("NoticeAccept", Block(source, "private Border NoticeCard()"), StringComparison.Ordinal);
        Assert.DoesNotContain("new Button", Block(source, "private Border NoticeCard()"), StringComparison.Ordinal);

        // And the button is the one in the labels, with a tappable height.
        Assert.Matches(@"_accept\s*=\s*new\(\)[^;]*MinimumHeightRequest\s*=\s*48", source);
    }

    [Fact]
    public void The_pinned_row_is_kept_above_the_floating_sos_button_and_the_sos_button_stays()
    {
        var source = Page();
        var grid = Block(source, "Content = new Grid");

        Assert.Matches(@"Padding\s*=\s*new Thickness\(16, 12, 16, ScreenInsets\.SosButtonFootprint \+ \d+\)", grid);

        // The safety button is not removed from this page.
        Assert.DoesNotContain("ControlTemplate = null", source, StringComparison.Ordinal);
    }

    [Fact]
    public void The_message_list_scrolls_and_the_input_row_is_outside_it()
    {
        var source = Page();

        Assert.Matches(@"_scroll\s*=\s*new ScrollView\s*\{\s*Content\s*=\s*_messages", source);
        Assert.DoesNotContain("_messages.Add(_inputRow", source, StringComparison.Ordinal);
        Assert.DoesNotContain("_messages.Add(_send", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Report_buttons_are_tall_enough_to_tap()
    {
        var message = Block(Page(), "private View MessageView(");

        Assert.Matches(@"PeerChatLabels\.Report,[\s\S]*MinimumHeightRequest\s*=\s*4[4-9]", message);
    }

    [Fact]
    public void Help_now_and_trusted_contacts_keep_their_buttons_in_a_scrolling_page_with_room_at_the_bottom()
    {
        // Neither has a button pinned below its ScrollView (nothing to hide);
        // their buttons are in the scrolling content, which ends 120 above the
        // bottom.
        foreach (var (folder, file) in new[] { ("Safety", "SosPage.cs"), ("Safety", "TrustedContactsPage.cs") })
        {
            var source = PageSource(folder, file);

            Assert.Contains("Content = new ScrollView", source, StringComparison.Ordinal);
            Assert.Contains("ScreenInsets.SosBottom", source, StringComparison.Ordinal);
            Assert.DoesNotContain("Grid.SetRow", source, StringComparison.Ordinal);
        }
    }

    // --- refusals ------------------------------------------------------------------------

    [Fact]
    public async Task A_403_on_the_first_load_says_it_is_for_parents_and_stops_polling()
    {
        var api = new FakePeerChatApi { ReadStatus = HttpStatusCode.Forbidden };
        var (panel, delay, _) = Panel(api);

        await panel.OpenAsync();
        await panel.CloseAsync();

        Assert.Equal(PeerChatState.NotAParent, panel.State);
        Assert.Equal(1, api.MessageReads);
        Assert.Equal(0, delay.Requested);
    }

    [Fact]
    public async Task A_404_on_the_first_load_says_the_chat_is_unavailable()
    {
        var api = new FakePeerChatApi { ReadStatus = HttpStatusCode.NotFound };
        var (panel, _, _) = Panel(api);

        await panel.OpenAsync();
        await panel.CloseAsync();

        Assert.Equal(PeerChatState.Unavailable, panel.State);
    }

    [Fact]
    public async Task A_server_with_the_chat_switched_off_is_not_asked_for_messages_at_all()
    {
        var api = new FakePeerChatApi { PeerChatEnabled = false };
        var (panel, _, _) = Panel(api);

        await panel.OpenAsync();

        Assert.Equal(PeerChatState.Unavailable, panel.State);
        Assert.Equal(0, api.MessageReads);
    }

    [Fact]
    public async Task A_429_on_send_becomes_the_bulgarian_slow_down_text_and_keeps_the_chat_open()
    {
        var api = new FakePeerChatApi { SendStatus = HttpStatusCode.TooManyRequests };
        var (panel, delay, _) = Panel(api);

        await panel.OpenAsync();
        await delay.WaitAsync();

        var sent = await panel.SendAsync("здравейте");

        Assert.False(sent);
        Assert.Equal(PeerChatLabels.TooFast, panel.Status);
        Assert.Equal(PeerChatState.Ready, panel.State);

        await panel.CloseAsync();
    }

    [Fact]
    public async Task A_403_on_send_becomes_the_parents_only_text_and_closes_the_chat()
    {
        var api = new FakePeerChatApi { SendStatus = HttpStatusCode.Forbidden };
        var (panel, delay, _) = Panel(api);

        await panel.OpenAsync();
        await delay.WaitAsync();

        Assert.False(await panel.SendAsync("здравейте"));

        Assert.Equal(PeerChatState.NotAParent, panel.State);
        Assert.False(panel.CanWrite);

        await panel.CloseAsync();
    }

    [Fact]
    public async Task A_400_on_send_shows_the_servers_own_bulgarian_explanation()
    {
        var api = new FakePeerChatApi
        {
            SendStatus = HttpStatusCode.BadRequest,
            SendError = "Не можеш да споделяш връзки (линкове). Опиши с думи.",
        };
        var (panel, delay, _) = Panel(api);

        await panel.OpenAsync();
        await delay.WaitAsync();

        Assert.False(await panel.SendAsync("виж example.com"));

        Assert.Equal("Не можеш да споделяш връзки (линкове). Опиши с думи.", panel.Status);
        Assert.Equal(PeerChatState.Ready, panel.State);

        await panel.CloseAsync();
    }

    [Fact]
    public async Task A_message_with_no_connection_says_so()
    {
        var api = new FakePeerChatApi { SendOffline = true };
        var (panel, delay, _) = Panel(api);

        await panel.OpenAsync();
        await delay.WaitAsync();

        Assert.False(await panel.SendAsync("здравейте"));
        Assert.Equal(PeerChatLabels.NoConnection, panel.Status);

        await panel.CloseAsync();
    }

    [Fact]
    public async Task An_empty_or_overlong_message_is_refused_on_the_device_without_a_request()
    {
        var api = new FakePeerChatApi();
        var (panel, delay, _) = Panel(api);

        await panel.OpenAsync();
        await delay.WaitAsync();

        Assert.False(await panel.SendAsync("   "));
        Assert.Equal(PeerChatLabels.EmptyMessage, panel.Status);

        Assert.False(await panel.SendAsync(new string('а', 501)));
        Assert.Contains("500", panel.Status);

        Assert.Equal(0, api.Sends);

        Assert.True(await panel.SendAsync(new string('а', 500)));
        Assert.Equal(1, api.Sends);

        await panel.CloseAsync();
    }

    [Fact]
    public async Task A_sent_message_appears_once_even_when_the_next_poll_returns_it_too()
    {
        var api = new FakePeerChatApi();
        var (panel, delay, _) = Panel(api);

        await panel.OpenAsync();
        await delay.WaitAsync();

        Assert.True(await panel.SendAsync("първо"));
        Assert.Single(panel.Messages);

        delay.Release();
        await delay.WaitAsync();

        Assert.Single(panel.Messages);
        Assert.True(panel.Messages[0].Mine);

        await panel.CloseAsync();
    }

    // --- polling ---------------------------------------------------------------------------

    [Fact]
    public async Task Polling_asks_only_for_what_is_newer_than_the_last_message_it_has()
    {
        var api = new FakePeerChatApi();
        api.Add(10, "Родител K7M4", "едно");
        api.Add(11, "Родител R2X9", "две");
        var (panel, delay, _) = Panel(api);

        await panel.OpenAsync();
        await delay.WaitAsync();

        Assert.Equal([null], api.AfterValues);
        Assert.Equal(["едно", "две"], panel.Messages.Select(message => message.Text));

        api.Add(12, "Родител R2X9", "три");
        delay.Release();
        await delay.WaitAsync();

        Assert.Equal([null, 11L], api.AfterValues);
        Assert.Equal(["едно", "две", "три"], panel.Messages.Select(message => message.Text));

        await panel.CloseAsync();
    }

    [Fact]
    public async Task Polling_waits_five_seconds_between_requests()
    {
        var api = new FakePeerChatApi();
        var (panel, delay, _) = Panel(api);

        await panel.OpenAsync();
        await delay.WaitAsync();

        Assert.Equal(TimeSpan.FromSeconds(5), delay.LastInterval);
        Assert.Equal(PeerChatPanel.PollInterval, delay.LastInterval);

        await panel.CloseAsync();
    }

    [Fact]
    public async Task Polling_stops_when_the_screen_closes_and_nothing_more_is_requested()
    {
        var api = new FakePeerChatApi();
        var (panel, delay, _) = Panel(api);

        await panel.OpenAsync();
        await delay.WaitAsync();

        Assert.True(panel.IsPolling);
        Assert.Equal(1, api.MessageReads);

        await panel.CloseAsync();

        Assert.False(panel.IsPolling);

        // The sleeping poll is released, as a clock would; it must do nothing.
        delay.Release();
        await Task.Delay(100);

        Assert.Equal(1, api.MessageReads);
        Assert.Equal(PeerChatState.Closed, panel.State);
    }

    [Fact]
    public async Task Closing_while_the_first_load_is_in_flight_starts_no_polling()
    {
        var gate = new TaskCompletionSource();
        var api = new FakePeerChatApi { ProfileGate = gate.Task };
        var (panel, delay, _) = Panel(api);

        var opening = panel.OpenAsync();
        await panel.CloseAsync();
        gate.SetResult();
        await opening;

        Assert.False(panel.IsPolling);
        Assert.Equal(0, api.MessageReads);
        Assert.Equal(0, delay.Requested);
    }

    [Fact]
    public async Task Reopening_after_a_close_polls_again()
    {
        var api = new FakePeerChatApi();
        var (panel, delay, _) = Panel(api);

        await panel.OpenAsync();
        await delay.WaitAsync();
        await panel.CloseAsync();

        await panel.OpenAsync();
        await delay.WaitAsync();

        Assert.Equal(2, api.MessageReads);
        Assert.True(panel.IsPolling);

        await panel.CloseAsync();
    }

    [Fact]
    public async Task A_message_hidden_on_the_server_disappears_at_the_next_full_refresh()
    {
        var api = new FakePeerChatApi();
        api.Add(1, "Родител K7M4", "ще бъде скрито");
        api.Add(2, "Родител R2X9", "остава");
        var (panel, delay, _) = Panel(api);

        await panel.OpenAsync();
        await delay.WaitAsync();

        Assert.Equal(2, panel.Messages.Count);

        api.Remove(1);

        // Polls that ask only for newer messages cannot notice it...
        for (var poll = 1; poll < PeerChatPanel.FullRefreshEvery; poll++)
        {
            delay.Release();
            await delay.WaitAsync();
        }

        Assert.Equal(2, panel.Messages.Count);

        // ...the next one fetches the whole page.
        delay.Release();
        await delay.WaitAsync();

        Assert.Equal(["остава"], panel.Messages.Select(message => message.Text));

        await panel.CloseAsync();
    }

    [Fact]
    public async Task Losing_the_connection_while_open_keeps_the_messages_and_recovers()
    {
        var api = new FakePeerChatApi();
        api.Add(1, "Родител K7M4", "едно");
        var (panel, delay, _) = Panel(api);

        await panel.OpenAsync();
        await delay.WaitAsync();

        api.Offline = true;
        delay.Release();
        await delay.WaitAsync();

        Assert.Equal(PeerChatState.Ready, panel.State);
        Assert.Single(panel.Messages);
        Assert.Equal(PeerChatLabels.NoConnection, panel.Status);

        api.Offline = false;
        delay.Release();
        await delay.WaitAsync();

        Assert.Null(panel.Status);

        await panel.CloseAsync();
    }

    [Fact]
    public async Task No_connection_on_the_first_load_offers_a_retry_that_works()
    {
        var api = new FakePeerChatApi { Offline = true };
        var (panel, delay, _) = Panel(api);

        await panel.OpenAsync();

        Assert.Equal(PeerChatState.Failed, panel.State);
        Assert.Equal(PeerChatLabels.NoConnection, panel.Status);

        api.Offline = false;
        await panel.RetryAsync();
        await delay.WaitAsync();

        Assert.Equal(PeerChatState.Ready, panel.State);

        await panel.CloseAsync();
    }

    // --- reporting ---------------------------------------------------------------------------

    [Fact]
    public async Task A_reported_message_leaves_the_list_and_does_not_come_back()
    {
        var api = new FakePeerChatApi();
        api.Add(1, "Родител K7M4", "лошо");
        api.Add(2, "Родител R2X9", "добро");
        var (panel, delay, _) = Panel(api);

        await panel.OpenAsync();
        await delay.WaitAsync();

        Assert.True(await panel.ReportAsync(1));

        Assert.Equal(PeerChatLabels.Reported, panel.Status);
        Assert.Equal(["добро"], panel.Messages.Select(message => message.Text));
        Assert.Equal([1L], api.Reports);

        // One report does not hide it for others, so the server still sends it.
        for (var poll = 0; poll < PeerChatPanel.FullRefreshEvery; poll++)
        {
            delay.Release();
            await delay.WaitAsync();
        }

        Assert.Equal(["добро"], panel.Messages.Select(message => message.Text));

        await panel.CloseAsync();
    }

    // --- the service ---------------------------------------------------------------------------

    [Fact]
    public async Task The_service_reads_the_servers_json_and_maps_each_status()
    {
        var api = new FakePeerChatApi();
        api.Add(5, "Родител K7M4", "здравей", mine: true);
        var service = Service(api);

        var messages = await service.GetAsync();

        var message = Assert.Single(messages);
        Assert.Equal(new PeerChatMessage(5, "Родител K7M4", "здравей", message.CreatedAt, true), message);

        api.ReadStatus = HttpStatusCode.Forbidden;
        Assert.Equal(PeerChatFailure.NotAParent, (await Assert.ThrowsAsync<PeerChatException>(() => service.GetAsync())).Failure);

        api.ReadStatus = HttpStatusCode.NotFound;
        Assert.Equal(PeerChatFailure.Unavailable, (await Assert.ThrowsAsync<PeerChatException>(() => service.GetAsync())).Failure);

        api.ReadStatus = HttpStatusCode.InternalServerError;
        Assert.Equal(PeerChatFailure.Unreachable, (await Assert.ThrowsAsync<PeerChatException>(() => service.GetAsync())).Failure);
    }

    [Fact]
    public async Task The_service_lets_a_cancelled_call_stay_cancelled()
    {
        var service = Service(new FakePeerChatApi());
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetAsync(null, cancelled.Token));
    }

    [Fact]
    public async Task The_profile_carries_the_chat_flag_and_retention_and_an_old_server_defaults_to_on()
    {
        var api = new FakePeerChatApi { PeerChatEnabled = false, RetentionDays = 30 };
        var profile = await new ProfileService(new WardlineApiClient(Client(api))).GetAsync();

        Assert.False(profile.PeerChatEnabled);
        Assert.Equal(30, profile.PeerChatRetentionDays);
        Assert.Equal(AppMode.Parent, profile.Mode);

        var old = JsonSerializer.Deserialize<ProfileResponse>(
            """{"userId":"u","mode":"parent"}""", new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

        Assert.True(old.PeerChatEnabled);
    }

    [Fact]
    public void The_privacy_text_lists_the_new_data_and_who_can_see_it()
    {
        var text = PrivacyLabels.PeerChatExplanation;

        Assert.Contains("съобщенията", text);
        Assert.Contains("криптирани", text);
        Assert.Contains("псевдонима", text);
        Assert.Contains("докладите", text);
        Assert.Contains("всички други родители", text);
        Assert.Contains("администратор", text);
        Assert.Contains("изкуствения интелект", text);
        Assert.Contains("14", text);
        Assert.Contains(text, c => c is >= 'Ѐ' and <= 'ӿ');
    }

    // --- helpers ---------------------------------------------------------------------------------

    private static HttpClient Client(FakePeerChatApi api) =>
        new(api, disposeHandler: false) { BaseAddress = new Uri("http://api.test") };

    private static PeerChatService Service(FakePeerChatApi api) => new(new WardlineApiClient(Client(api)));

    private static (PeerChatPanel Panel, ManualDelay Delay, FakeNoticeStore Notice) Panel(
        FakePeerChatApi api, bool acknowledged = true) =>
        Panel(api, new FakeNoticeStore(acknowledged));

    private static (PeerChatPanel Panel, ManualDelay Delay, FakeNoticeStore Notice) Panel(
        FakePeerChatApi api, FakeNoticeStore notice)
    {
        var delay = new ManualDelay();
        var panel = new PeerChatPanel(
            Service(api), new ProfileService(new WardlineApiClient(Client(api))), notice, delay.Delay);

        return (panel, delay, notice);
    }

    private sealed class FakeNoticeStore(bool acknowledged) : IPeerChatNoticeStore
    {
        public bool HasAcknowledged { get; private set; } = acknowledged;

        public void MarkAcknowledged() => HasAcknowledged = true;
    }

    private sealed class FakeConsent : IConsentStore
    {
        public bool HasConsented { get; set; }

        public void MarkConsented() => HasConsented = true;
    }

    // A clock the test turns by hand: the polling loop sleeps until Release.
    private sealed class ManualDelay
    {
        private readonly SemaphoreSlim _sleeping = new(0);
        private TaskCompletionSource? _pending;

        public int Requested { get; private set; }

        public TimeSpan LastInterval { get; private set; }

        public Task Delay(TimeSpan interval, CancellationToken cancellationToken)
        {
            var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            cancellationToken.Register(() => pending.TrySetCanceled(cancellationToken));

            _pending = pending;
            Requested++;
            LastInterval = interval;
            _sleeping.Release();

            return pending.Task;
        }

        // Returns once the loop has finished a poll and is asleep again.
        public async Task WaitAsync()
        {
            if (!await _sleeping.WaitAsync(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The polling loop never went back to sleep.");
            }
        }

        public void Release() => _pending?.TrySetResult();
    }

    private sealed class FakePeerChatApi : HttpMessageHandler
    {
        private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

        private readonly List<PeerChatMessage> _messages = [];

        public bool PeerChatEnabled { get; set; } = true;

        public int RetentionDays { get; set; } = 14;

        public HttpStatusCode? ReadStatus { get; set; }

        public HttpStatusCode? SendStatus { get; set; }

        public string? SendError { get; set; }

        public bool Offline { get; set; }

        public bool SendOffline { get; set; }

        public Task? ProfileGate { get; set; }

        public int MessageReads { get; private set; }

        public int Sends { get; private set; }

        public List<long?> AfterValues { get; } = [];

        public List<long> Reports { get; } = [];

        public void Add(long id, string pseudonym, string text, bool mine = false) =>
            _messages.Add(new PeerChatMessage(id, pseudonym, text, DateTimeOffset.UtcNow, mine));

        public void Remove(long id) => _messages.RemoveAll(message => message.Id == id);

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;

            if (path == "/profile")
            {
                if (ProfileGate is not null)
                {
                    await ProfileGate;
                }

                return Json(
                    HttpStatusCode.OK,
                    new ProfileResponse("user", "parent", PeerChatEnabled, RetentionDays));
            }

            if (Offline && !(request.Method == HttpMethod.Post))
            {
                throw new HttpRequestException("Connection refused.");
            }

            if (path == "/peer-chat/messages" && request.Method == HttpMethod.Get)
            {
                MessageReads++;
                AfterValues.Add(long.TryParse(
                    System.Web.HttpUtility.ParseQueryString(request.RequestUri.Query)["after"], out var after) ? after : null);

                if (ReadStatus is { } status)
                {
                    return new HttpResponseMessage(status);
                }

                var visible = AfterValues[^1] is { } last
                    ? _messages.Where(message => message.Id > last)
                    : _messages;

                return Json(HttpStatusCode.OK, visible.ToList());
            }

            if (path == "/peer-chat/messages" && request.Method == HttpMethod.Post)
            {
                if (SendOffline)
                {
                    throw new HttpRequestException("Connection refused.");
                }

                Sends++;

                if (SendStatus is { } status)
                {
                    var response = new HttpResponseMessage(status);

                    if (SendError is not null)
                    {
                        response.Content = JsonContent.Create(
                            new { error = new { code = "validation_error", message = SendError } });
                    }

                    return response;
                }

                var body = await request.Content!.ReadFromJsonAsync<JsonElement>(cancellationToken);
                var created = new PeerChatMessage(
                    100 + _messages.Count, "Родител W3N8", body.GetProperty("text").GetString()!, DateTimeOffset.UtcNow, true);

                _messages.Add(created);

                return Json(HttpStatusCode.Created, created);
            }

            if (path.EndsWith("/report", StringComparison.Ordinal) && request.Method == HttpMethod.Post)
            {
                Reports.Add(long.Parse(path.Split('/')[^2]));

                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private static HttpResponseMessage Json<T>(HttpStatusCode status, T body) =>
            new(status) { Content = JsonContent.Create(body, options: Web) };
    }
}
