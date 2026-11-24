using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WardlineAI.Api.Contracts.PeerChat;
using WardlineAI.Api.Entities.PeerChat;
using WardlineAI.Api.Services.PeerChat;

namespace WardlineAI.Api.Tests;

// The parents' room: who can reach it (only parent mode, on the server), what
// may be posted, the abuse limits, reporting and moderation, retention, and the
// off switch. The app-side half is in the client's tests.
[Collection(nameof(PostgresCollection))]
public partial class PeerChatTests(PostgresFixture fixture)
{
    private const string Password = "a-good-enough-password";

    private WardlineApiFactory CreateFactory(params (string Key, string Value)[] overrides) =>
        new(
            connectionString: fixture.ConnectionString,
            configurationOverrides: overrides.ToDictionary(pair => pair.Key, pair => (string?)pair.Value));

    // --- who can reach it ----------------------------------------------------------

    [Theory]
    [InlineData(null)]
    [InlineData("problem")]
    [InlineData("friend")]
    public async Task A_user_who_is_not_in_parent_mode_gets_403_on_read_and_write(string? mode)
    {
        using var factory = CreateFactory();
        var user = await SignInAsync(factory, mode);

        var read = await user.Client.GetAsync("/peer-chat/messages");
        var write = await user.Client.PostAsJsonAsync("/peer-chat/messages", new { text = "Здравейте" });
        var report = await user.Client.PostAsync("/peer-chat/messages/1/report", null);

        Assert.Equal(HttpStatusCode.Forbidden, read.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, write.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, report.StatusCode);
    }

    [Fact]
    public async Task A_refused_write_stores_nothing()
    {
        using var factory = CreateFactory();
        var user = await SignInAsync(factory, "problem");
        var text = Unique();

        await user.Client.PostAsJsonAsync("/peer-chat/messages", new { text });

        await using var context = fixture.CreateContext();
        Assert.Equal(0, await context.PeerMessages.CountAsync(message => message.UserId == user.Id));
    }

    [Fact]
    public async Task The_room_needs_a_session()
    {
        using var factory = CreateFactory();

        var response = await factory.CreateClient().GetAsync("/peer-chat/messages");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_parent_can_post_and_read_it_back_and_another_parent_sees_it()
    {
        using var factory = CreateFactory();
        var first = await SignInAsync(factory, "parent");
        var second = await SignInAsync(factory, "parent");
        var text = Unique();

        var posted = await first.Client.PostAsJsonAsync("/peer-chat/messages", new { text });

        Assert.Equal(HttpStatusCode.Created, posted.StatusCode);

        var created = (await posted.Content.ReadFromJsonAsync<PeerMessageResponse>())!;
        Assert.Equal(text, created.Text);
        Assert.True(created.Mine);

        var seenBySecond = (await ListAsync(second.Client)).Single(message => message.Text == text);
        Assert.Equal(created.Id, seenBySecond.Id);
        Assert.False(seenBySecond.Mine);

        var seenByFirst = (await ListAsync(first.Client)).Single(message => message.Text == text);
        Assert.True(seenByFirst.Mine);
    }

    [Fact]
    public async Task Switching_out_of_parent_mode_loses_access_and_switching_back_restores_it()
    {
        using var factory = CreateFactory();
        var user = await SignInAsync(factory, "parent");

        Assert.Equal(HttpStatusCode.OK, (await user.Client.GetAsync("/peer-chat/messages")).StatusCode);

        await user.Client.PatchAsJsonAsync("/profile/mode", new { mode = "problem" });

        Assert.Equal(HttpStatusCode.Forbidden, (await user.Client.GetAsync("/peer-chat/messages")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await user.Client.PostAsJsonAsync("/peer-chat/messages", new { text = "ще пиша" })).StatusCode);

        await user.Client.PatchAsJsonAsync("/profile/mode", new { mode = "parent" });

        Assert.Equal(HttpStatusCode.OK, (await user.Client.GetAsync("/peer-chat/messages")).StatusCode);
    }

    // --- what may be posted --------------------------------------------------------

    [Fact]
    public async Task A_message_of_exactly_500_characters_is_accepted_and_501_is_not()
    {
        using var factory = CreateFactory();
        var user = await SignInAsync(factory, "parent");

        var ok = await user.Client.PostAsJsonAsync("/peer-chat/messages", new { text = new string('а', 500) });
        var tooLong = await user.Client.PostAsJsonAsync("/peer-chat/messages", new { text = new string('а', 501) });

        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Contains("500", await Message(tooLong));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\n\t")]
    public async Task An_empty_message_is_refused(string text)
    {
        using var factory = CreateFactory();
        var user = await SignInAsync(factory, "parent");

        var response = await user.Client.PostAsJsonAsync("/peer-chat/messages", new { text });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_missing_body_field_is_refused()
    {
        using var factory = CreateFactory();
        var user = await SignInAsync(factory, "parent");

        var response = await user.Client.PostAsJsonAsync("/peer-chat/messages", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("виж https://example.com/нещо")]
    [InlineData("виж http://localhost:8080")]
    [InlineData("виж www.example.org")]
    [InlineData("пиши ми в t.me/someone")]
    [InlineData("сайтът е abv.bg")]
    [InlineData("HTTPS://EXAMPLE.COM")]
    public async Task A_link_is_refused_with_a_bulgarian_explanation(string text)
    {
        using var factory = CreateFactory();
        var user = await SignInAsync(factory, "parent");

        var response = await user.Client.PostAsJsonAsync("/peer-chat/messages", new { text });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("връзки", await Message(response));
    }

    [Theory]
    [InlineData("пиши на ivan@example.com")]
    [InlineData("мейлът ми: мария.петрова@abv.bg")]
    [InlineData("a_b+c@d.e")]
    public async Task An_email_address_is_refused_with_a_bulgarian_explanation(string text)
    {
        using var factory = CreateFactory();
        var user = await SignInAsync(factory, "parent");

        var response = await user.Client.PostAsJsonAsync("/peer-chat/messages", new { text });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("имейл", await Message(response));
    }

    [Theory]
    [InlineData("0888123456")]
    [InlineData("0888 123 456")]
    [InlineData("+359 88 123 4567")]
    [InlineData("088-812-34-56")]
    [InlineData("(02) 987 65 43")]
    [InlineData("обади ми се на 0888.123.456 вечерта")]
    [InlineData("1234567")]
    public async Task A_phone_like_number_is_refused_with_a_bulgarian_explanation(string text)
    {
        using var factory = CreateFactory();
        var user = await SignInAsync(factory, "parent");

        var response = await user.Client.PostAsJsonAsync("/peer-chat/messages", new { text });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("телефонни номера", await Message(response));
    }

    [Theory]
    [InlineData("Синът ми е на 15 години и не говори с мен")]
    [InlineData("Започна на 12 и сега е 16 - минаха 4 години")]
    [InlineData("Звъннах на 112, но не беше нужно")]
    [InlineData("123456")]
    [InlineData("Ами... не знам. Добре.Може би.")]
    [InlineData("Как се справяте? :) 👨‍👩‍👧")]
    public async Task Ordinary_text_with_small_numbers_is_accepted(string text)
    {
        using var factory = CreateFactory();
        var user = await SignInAsync(factory, "parent");

        var response = await user.Client.PostAsJsonAsync("/peer-chat/messages", new { text });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Theory]
    [InlineData("текст\u0000скрит")]
    [InlineData("текст\u202Eобърнат")]
    [InlineData("нула\u200Bширина")]
    public async Task Control_and_direction_override_characters_are_refused(string text)
    {
        using var factory = CreateFactory();
        var user = await SignInAsync(factory, "parent");

        var response = await user.Client.PostAsJsonAsync("/peer-chat/messages", new { text });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Markup_is_stored_and_returned_as_the_plain_text_it_is()
    {
        using var factory = CreateFactory();
        var user = await SignInAsync(factory, "parent");
        var text = $"<b>{Unique()}</b> &amp; <script>x</script>";

        await user.Client.PostAsJsonAsync("/peer-chat/messages", new { text });

        Assert.Contains(await ListAsync(user.Client), message => message.Text == text);
    }

    [Fact]
    public async Task A_refused_message_does_not_spend_the_allowance()
    {
        using var factory = CreateFactory(
            ("PeerChat:MinSecondsBetweenMessages", "0"), ("PeerChat:MessagesPerMinute", "2"));
        var user = await SignInAsync(factory, "parent");

        for (var attempt = 0; attempt < 5; attempt++)
        {
            await user.Client.PostAsJsonAsync("/peer-chat/messages", new { text = "0888123456" });
        }

        var first = await user.Client.PostAsJsonAsync("/peer-chat/messages", new { text = Unique() });

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
    }

    // --- abuse limits ----------------------------------------------------------------

    [Fact]
    public async Task Two_messages_closer_than_the_spacing_are_refused_with_429_and_a_bulgarian_message()
    {
        using var factory = CreateFactory(("PeerChat:MinSecondsBetweenMessages", "3"));
        var user = await SignInAsync(factory, "parent");

        var first = await user.Client.PostAsJsonAsync("/peer-chat/messages", new { text = Unique() });
        var second = await user.Client.PostAsJsonAsync("/peer-chat/messages", new { text = Unique() });

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        var error = (await second.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error");

        Assert.Equal("rate_limited", error.GetProperty("code").GetString());
        Assert.Contains("Изчакай", error.GetProperty("message").GetString());
    }

    [Fact]
    public async Task The_spacing_is_per_person()
    {
        using var factory = CreateFactory(("PeerChat:MinSecondsBetweenMessages", "3"));
        var one = await SignInAsync(factory, "parent");
        var other = await SignInAsync(factory, "parent");

        Assert.Equal(
            HttpStatusCode.Created,
            (await one.Client.PostAsJsonAsync("/peer-chat/messages", new { text = Unique() })).StatusCode);
        Assert.Equal(
            HttpStatusCode.Created,
            (await other.Client.PostAsJsonAsync("/peer-chat/messages", new { text = Unique() })).StatusCode);
    }

    [Fact]
    public async Task More_than_the_per_minute_allowance_is_refused_with_429()
    {
        using var factory = CreateFactory(
            ("PeerChat:MinSecondsBetweenMessages", "0"), ("PeerChat:MessagesPerMinute", "3"));
        var user = await SignInAsync(factory, "parent");

        var statuses = new List<HttpStatusCode>();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            statuses.Add((await user.Client.PostAsJsonAsync("/peer-chat/messages", new { text = Unique() })).StatusCode);
        }

        Assert.Equal(
            [
                HttpStatusCode.Created, HttpStatusCode.Created, HttpStatusCode.Created,
                HttpStatusCode.TooManyRequests, HttpStatusCode.TooManyRequests,
            ],
            statuses);
    }

    [Fact]
    public void The_shipped_defaults_are_one_message_per_three_seconds_and_twenty_a_minute()
    {
        var options = new WardlineAI.Api.Configuration.PeerChatOptions();

        Assert.Equal(3, options.MinSecondsBetweenMessages);
        Assert.Equal(20, options.MessagesPerMinute);
        Assert.Equal(500, options.MaxMessageLength);
        Assert.Equal(3, options.HideAfterReports);
        Assert.Equal(14, options.RetentionDays);
        Assert.True(options.Enabled);
        Assert.Equal(50, options.PageSize);
    }

    // --- reading ---------------------------------------------------------------------

    [Fact]
    public async Task After_returns_only_newer_messages_and_a_page_is_the_last_fifty()
    {
        using var factory = CreateFactory(("PeerChat:PageSize", "5"));
        var user = await SignInAsync(factory, "parent");

        var ids = new List<long>();
        var marker = Unique();

        for (var index = 0; index < 7; index++)
        {
            var posted = await user.Client.PostAsJsonAsync("/peer-chat/messages", new { text = $"{marker} {Letters(index)}" });
            ids.Add((await posted.Content.ReadFromJsonAsync<PeerMessageResponse>())!.Id);
        }

        var latest = await ListAsync(user.Client);

        Assert.Equal(5, latest.Count);
        Assert.Equal(ids.TakeLast(5), latest.Select(message => message.Id));
        Assert.Equal(latest.Select(message => message.Id).Order(), latest.Select(message => message.Id));

        var newer = await ListAsync(user.Client, after: ids[4]);

        Assert.Equal(ids.Skip(5), newer.Select(message => message.Id));
        Assert.Empty(await ListAsync(user.Client, after: ids[^1]));
    }

    // --- pseudonyms ------------------------------------------------------------------

    [Fact]
    public async Task A_pseudonym_is_stable_per_user_and_reveals_no_identifier()
    {
        using var factory = CreateFactory();
        var user = await SignInAsync(factory, "parent");

        var one = await PostAsync(user, Unique());
        var two = await PostAsync(user, Unique());

        Assert.Matches(PseudonymPattern(), one.Pseudonym);
        Assert.Equal(one.Pseudonym, two.Pseudonym);

        var raw = await user.Client.GetStringAsync("/peer-chat/messages");

        Assert.DoesNotContain(user.Id.ToString(), raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(user.Id.ToString("N"), raw, StringComparison.OrdinalIgnoreCase);

        using var document = JsonDocument.Parse(raw);

        foreach (var message in document.RootElement.EnumerateArray())
        {
            var names = message.EnumerateObject().Select(property => property.Name).Order().ToList();

            Assert.Equal(["createdAt", "id", "mine", "pseudonym", "text"], names);
        }

        // The posting response carries nothing more than that either.
        Assert.DoesNotContain(user.Id.ToString(), JsonSerializer.Serialize(one), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task The_pseudonym_does_not_change_when_the_server_restarts()
    {
        var user = default(SignedIn);
        string first;

        using (var factory = CreateFactory())
        {
            user = await SignInAsync(factory, "parent");
            first = (await PostAsync(user, Unique())).Pseudonym;
        }

        using var restarted = CreateFactory();
        var again = restarted.CreateClient();
        again.DefaultRequestHeaders.Authorization = user.Client.DefaultRequestHeaders.Authorization;

        // Same user, same token, a fresh process: derived, not remembered.
        var second = (await PostAsync(new SignedIn(again, user.Id), Unique())).Pseudonym;

        Assert.Equal(first, second);
    }

    [Fact]
    public void Pseudonyms_are_four_unambiguous_characters_and_spread_over_the_whole_range()
    {
        using var factory = CreateFactory();
        var pseudonyms = factory.Services.GetRequiredService<PeerPseudonyms>();

        var names = Enumerable.Range(0, 2000).Select(_ => pseudonyms.For(Guid.NewGuid())).ToList();

        Assert.All(names, name => Assert.Matches(PseudonymPattern(), name));
        Assert.True(names.Distinct().Count() > 1990);
        Assert.DoesNotContain(names, name => name["Родител ".Length..].IndexOfAny(['0', '1', 'O', 'I', 'L']) >= 0);
    }

    // --- storage ---------------------------------------------------------------------

    [Fact]
    public async Task The_body_is_encrypted_in_the_database()
    {
        using var factory = CreateFactory();
        var user = await SignInAsync(factory, "parent");
        var text = "Тайна " + Unique();

        var created = await PostAsync(user, text);

        await using var context = fixture.CreateContext();
        var stored = await context.PeerMessages.SingleAsync(message => message.Id == created.Id);

        Assert.DoesNotContain(text, Encoding.UTF8.GetString(stored.EncryptedBody), StringComparison.Ordinal);
        Assert.DoesNotContain(text, Encoding.Latin1.GetString(stored.EncryptedBody), StringComparison.Ordinal);

        using var scope = factory.Services.CreateScope();
        var encryption = scope.ServiceProvider.GetRequiredService<IEncryptionService>();

        Assert.Equal(text, encryption.Decrypt(stored.EncryptedBody));
        Assert.Equal(created.Pseudonym, stored.Pseudonym);
        Assert.False(stored.Hidden);
    }

    [Fact]
    public async Task Deleting_the_account_removes_the_persons_messages()
    {
        using var factory = CreateFactory();
        var leaving = await SignInAsync(factory, "parent");
        var staying = await SignInAsync(factory, "parent");
        var gone = Unique();
        var kept = Unique();

        await PostAsync(leaving, gone);
        await PostAsync(staying, kept);

        var deleted = await leaving.Client.DeleteAsync("/profile");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        var visible = await ListAsync(staying.Client);

        Assert.DoesNotContain(visible, message => message.Text == gone);
        Assert.Contains(visible, message => message.Text == kept);
    }

    // --- reporting -------------------------------------------------------------------

    [Fact]
    public async Task A_report_is_accepted_and_the_same_person_reporting_again_counts_once()
    {
        using var factory = CreateFactory();
        var author = await SignInAsync(factory, "parent");
        var reporter = await SignInAsync(factory, "parent");
        var message = await PostAsync(author, Unique());

        var first = await reporter.Client.PostAsync($"/peer-chat/messages/{message.Id}/report", null);
        var again = await reporter.Client.PostAsync($"/peer-chat/messages/{message.Id}/report", null);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);

        await using var context = fixture.CreateContext();
        Assert.Equal(1, await context.PeerMessageReports.CountAsync(report => report.MessageId == message.Id));
    }

    [Fact]
    public async Task The_database_itself_refuses_a_second_report_by_the_same_person()
    {
        using var factory = CreateFactory();
        var author = await SignInAsync(factory, "parent");
        var reporter = await SignInAsync(factory, "parent");
        var message = await PostAsync(author, Unique());

        await using var context = fixture.CreateContext();
        context.PeerMessageReports.Add(new PeerMessageReport { MessageId = message.Id, ReporterId = reporter.Id });
        await context.SaveChangesAsync();

        await using var other = fixture.CreateContext();
        other.PeerMessageReports.Add(new PeerMessageReport { MessageId = message.Id, ReporterId = reporter.Id });

        await Assert.ThrowsAsync<DbUpdateException>(() => other.SaveChangesAsync());
    }

    [Fact]
    public async Task A_person_cannot_report_their_own_message()
    {
        using var factory = CreateFactory();
        var author = await SignInAsync(factory, "parent");
        var message = await PostAsync(author, Unique());

        var response = await author.Client.PostAsync($"/peer-chat/messages/{message.Id}/report", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        await using var context = fixture.CreateContext();
        Assert.Equal(0, await context.PeerMessageReports.CountAsync(report => report.MessageId == message.Id));
    }

    [Fact]
    public async Task Reporting_a_message_that_does_not_exist_is_404()
    {
        using var factory = CreateFactory();
        var reporter = await SignInAsync(factory, "parent");

        var response = await reporter.Client.PostAsync("/peer-chat/messages/999999999/report", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Three_distinct_reports_hide_a_message_and_two_do_not()
    {
        using var factory = CreateFactory();
        var author = await SignInAsync(factory, "parent");
        var reporters = new[]
        {
            await SignInAsync(factory, "parent"),
            await SignInAsync(factory, "parent"),
            await SignInAsync(factory, "parent"),
        };
        var text = Unique();
        var message = await PostAsync(author, text);

        await reporters[0].Client.PostAsync($"/peer-chat/messages/{message.Id}/report", null);
        await reporters[1].Client.PostAsync($"/peer-chat/messages/{message.Id}/report", null);

        Assert.Contains(await ListAsync(reporters[2].Client), shown => shown.Text == text);

        await reporters[2].Client.PostAsync($"/peer-chat/messages/{message.Id}/report", null);

        // Hidden for everyone, the author included.
        Assert.DoesNotContain(await ListAsync(reporters[0].Client), shown => shown.Text == text);
        Assert.DoesNotContain(await ListAsync(author.Client), shown => shown.Text == text);
        Assert.DoesNotContain(await ListAsync(author.Client, after: message.Id - 1), shown => shown.Text == text);

        await using var context = fixture.CreateContext();
        var stored = await context.PeerMessages.SingleAsync(row => row.Id == message.Id);
        Assert.True(stored.Hidden);
    }

    [Fact]
    public async Task One_person_reporting_three_times_does_not_hide_a_message()
    {
        using var factory = CreateFactory();
        var author = await SignInAsync(factory, "parent");
        var reporter = await SignInAsync(factory, "parent");
        var text = Unique();
        var message = await PostAsync(author, text);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            await reporter.Client.PostAsync($"/peer-chat/messages/{message.Id}/report", null);
        }

        Assert.Contains(await ListAsync(author.Client), shown => shown.Text == text);
    }

    [Fact]
    public async Task A_hidden_message_cannot_be_reported_further()
    {
        using var factory = CreateFactory(("PeerChat:HideAfterReports", "1"));
        var author = await SignInAsync(factory, "parent");
        var first = await SignInAsync(factory, "parent");
        var second = await SignInAsync(factory, "parent");
        var message = await PostAsync(author, Unique());

        await first.Client.PostAsync($"/peer-chat/messages/{message.Id}/report", null);

        var response = await second.Client.PostAsync($"/peer-chat/messages/{message.Id}/report", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Concurrent_third_and_fourth_reports_still_hide_the_message()
    {
        using var factory = CreateFactory();
        var author = await SignInAsync(factory, "parent");
        var reporters = new List<SignedIn>();

        for (var index = 0; index < 3; index++)
        {
            reporters.Add(await SignInAsync(factory, "parent"));
        }

        var message = await PostAsync(author, Unique());

        await Task.WhenAll(reporters.Select(reporter =>
            reporter.Client.PostAsync($"/peer-chat/messages/{message.Id}/report", null)));

        await using var context = fixture.CreateContext();
        Assert.True((await context.PeerMessages.SingleAsync(row => row.Id == message.Id)).Hidden);
    }

    // --- administrators --------------------------------------------------------------

    [Theory]
    [InlineData("anonymous")]
    [InlineData("parent")]
    public async Task A_normal_user_gets_403_from_the_admin_endpoints(string kind)
    {
        using var factory = CreateFactory();
        var user = await SignInAsync(factory, kind == "parent" ? "parent" : null);

        var list = await user.Client.GetAsync("/admin/peer-chat/reported");
        var delete = await user.Client.DeleteAsync("/admin/peer-chat/messages/1");

        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
    }

    [Fact]
    public async Task The_admin_endpoints_need_a_session()
    {
        using var factory = CreateFactory();

        var response = await factory.CreateClient().GetAsync("/admin/peer-chat/reported");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task An_admin_lists_reported_messages_with_their_text_and_count_but_no_identifiers()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);
        var author = await SignInAsync(factory, "parent");
        var reporterOne = await SignInAsync(factory, "parent");
        var reporterTwo = await SignInAsync(factory, "parent");
        var text = Unique();
        var message = await PostAsync(author, text);
        var unreported = await PostAsync(author, Unique());

        await reporterOne.Client.PostAsync($"/peer-chat/messages/{message.Id}/report", null);
        await reporterTwo.Client.PostAsync($"/peer-chat/messages/{message.Id}/report", null);

        var raw = await admin.GetStringAsync("/admin/peer-chat/reported");
        var listed = JsonSerializer.Deserialize<List<AdminPeerMessageResponse>>(
            raw, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

        var entry = Assert.Single(listed, row => row.Id == message.Id);
        Assert.Equal(text, entry.Text);
        Assert.Equal(2, entry.ReportCount);
        Assert.False(entry.Hidden);
        Assert.DoesNotContain(listed, row => row.Id == unreported.Id);

        foreach (var id in new[] { author.Id, reporterOne.Id, reporterTwo.Id })
        {
            Assert.DoesNotContain(id.ToString(), raw, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task A_hidden_message_is_still_listed_for_the_admin()
    {
        using var factory = CreateFactory(("PeerChat:HideAfterReports", "1"));
        var admin = await AdminClientAsync(factory);
        var author = await SignInAsync(factory, "parent");
        var reporter = await SignInAsync(factory, "parent");
        var message = await PostAsync(author, Unique());

        await reporter.Client.PostAsync($"/peer-chat/messages/{message.Id}/report", null);

        var listed = await admin.GetFromJsonAsync<List<AdminPeerMessageResponse>>(
            "/admin/peer-chat/reported", new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.True(Assert.Single(listed!, row => row.Id == message.Id).Hidden);
    }

    [Fact]
    public async Task An_admin_can_delete_a_message_and_its_reports_go_with_it()
    {
        using var factory = CreateFactory();
        var admin = await AdminClientAsync(factory);
        var author = await SignInAsync(factory, "parent");
        var reporter = await SignInAsync(factory, "parent");
        var text = Unique();
        var message = await PostAsync(author, text);

        await reporter.Client.PostAsync($"/peer-chat/messages/{message.Id}/report", null);

        var deleted = await admin.DeleteAsync($"/admin/peer-chat/messages/{message.Id}");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.DoesNotContain(await ListAsync(author.Client), shown => shown.Text == text);

        await using var context = fixture.CreateContext();
        Assert.False(await context.PeerMessages.AnyAsync(row => row.Id == message.Id));
        Assert.False(await context.PeerMessageReports.AnyAsync(row => row.MessageId == message.Id));

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await admin.DeleteAsync($"/admin/peer-chat/messages/{message.Id}")).StatusCode);
    }

    // --- retention -------------------------------------------------------------------

    [Fact]
    public async Task The_retention_job_deletes_messages_older_than_the_window_and_their_reports()
    {
        using var factory = CreateFactory();
        var author = await SignInAsync(factory, "parent");
        var reporter = await SignInAsync(factory, "parent");

        var old = await PostAsync(author, Unique());
        var recent = await PostAsync(author, Unique());

        await reporter.Client.PostAsync($"/peer-chat/messages/{old.Id}/report", null);

        await using (var context = fixture.CreateContext())
        {
            await context.PeerMessages.Where(row => row.Id == old.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.CreatedAt, DateTimeOffset.UtcNow.AddDays(-15)));
            await context.PeerMessages.Where(row => row.Id == recent.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.CreatedAt, DateTimeOffset.UtcNow.AddDays(-13)));
        }

        var job = factory.Services.GetRequiredService<PeerChatRetentionJob>();

        var deleted = await job.RunOnceAsync();

        Assert.True(deleted >= 1);

        await using var check = fixture.CreateContext();
        Assert.False(await check.PeerMessages.AnyAsync(row => row.Id == old.Id));
        Assert.False(await check.PeerMessageReports.AnyAsync(row => row.MessageId == old.Id));
        Assert.True(await check.PeerMessages.AnyAsync(row => row.Id == recent.Id));
    }

    [Fact]
    public async Task The_retention_window_is_configurable()
    {
        using var factory = CreateFactory(("PeerChat:RetentionDays", "1"));
        var author = await SignInAsync(factory, "parent");

        var twoDays = await PostAsync(author, Unique());
        var twelveHours = await PostAsync(author, Unique());

        await using (var context = fixture.CreateContext())
        {
            await context.PeerMessages.Where(row => row.Id == twoDays.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.CreatedAt, DateTimeOffset.UtcNow.AddDays(-2)));
            await context.PeerMessages.Where(row => row.Id == twelveHours.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.CreatedAt, DateTimeOffset.UtcNow.AddHours(-12)));
        }

        await factory.Services.GetRequiredService<PeerChatRetentionJob>().RunOnceAsync();

        await using var check = fixture.CreateContext();
        Assert.False(await check.PeerMessages.AnyAsync(row => row.Id == twoDays.Id));
        Assert.True(await check.PeerMessages.AnyAsync(row => row.Id == twelveHours.Id));
    }

    // --- the off switch --------------------------------------------------------------

    [Fact]
    public async Task When_disabled_every_endpoint_answers_404_and_the_profile_says_so()
    {
        using var factory = CreateFactory(("PeerChat:Enabled", "false"));
        var parent = await SignInAsync(factory, "parent");
        var admin = await AdminClientAsync(factory);

        Assert.Equal(HttpStatusCode.NotFound, (await parent.Client.GetAsync("/peer-chat/messages")).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await parent.Client.PostAsJsonAsync("/peer-chat/messages", new { text = "ало" })).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound, (await parent.Client.PostAsync("/peer-chat/messages/1/report", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/admin/peer-chat/reported")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync("/admin/peer-chat/messages/1")).StatusCode);

        var profile = await parent.Client.GetFromJsonAsync<ProfileResponse>("/profile");

        Assert.False(profile!.PeerChatEnabled);
    }

    [Fact]
    public async Task When_enabled_the_profile_says_so()
    {
        using var factory = CreateFactory();
        var parent = await SignInAsync(factory, "parent");

        var profile = await parent.Client.GetFromJsonAsync<ProfileResponse>("/profile");

        Assert.True(profile!.PeerChatEnabled);
    }

    // --- not the classifier ----------------------------------------------------------

    [Fact]
    public async Task Posting_never_calls_the_ai_service()
    {
        var calls = 0;
        using var factory = new WardlineApiFactory(
            connectionString: fixture.ConnectionString,
            aiHandler: new CountingHandler(() => calls++));
        var user = await SignInAsync(factory, "parent");

        await PostAsync(user, "Не мога да спя от притеснение за него");
        await ListAsync(user.Client);

        Assert.Equal(0, calls);
    }

    private sealed class CountingHandler(Action onCall) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            onCall();

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }
    }

    // --- helpers ---------------------------------------------------------------------

    private readonly record struct SignedIn(HttpClient Client, Guid Id);

    private static async Task<SignedIn> SignInAsync(WardlineApiFactory factory, string? mode)
    {
        var created = await factory.CreateClient().PostAsync("/session", null);
        created.EnsureSuccessStatusCode();

        var session = (await created.Content.ReadFromJsonAsync<SessionResponse>())!;

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.SessionToken);

        if (mode is not null)
        {
            (await client.PatchAsJsonAsync("/profile/mode", new { mode })).EnsureSuccessStatusCode();
        }

        return new SignedIn(client, Guid.Parse(session.UserId));
    }

    private static async Task<PeerMessageResponse> PostAsync(SignedIn user, string text)
    {
        var response = await user.Client.PostAsJsonAsync("/peer-chat/messages", new { text });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<PeerMessageResponse>())!;
    }

    private static async Task<List<PeerMessageResponse>> ListAsync(HttpClient client, long? after = null)
    {
        var url = after is { } id ? $"/peer-chat/messages?after={id}" : "/peer-chat/messages";
        var response = await client.GetAsync(url);

        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<List<PeerMessageResponse>>(
            new JsonSerializerOptions(JsonSerializerDefaults.Web)))!;
    }

    private static async Task<string> Message(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetProperty("message").GetString()!;

    // Letters only: a GUID's digits could, by chance, look like a phone number
    // to the very rule under test.
    private static string Unique() => Letters(Guid.NewGuid().ToByteArray().Take(10).Select(b => (int)b).ToArray());

    private static string Letters(int value) => Letters([value]);

    private static string Letters(int[] values) =>
        new(values.Select(value => (char)('a' + value % 26)).ToArray());

    [GeneratedRegex(@"^Родител [ABCDEFGHJKMNPQRSTUVWXYZ2-9]{4}$")]
    private static partial Regex PseudonymPattern();

    private static async Task<HttpClient> AdminClientAsync(WardlineApiFactory factory)
    {
        var username = "ad" + Guid.NewGuid().ToString("N")[..10];

        using (var scope = factory.Services.CreateScope())
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [AdminAccountSeeder.UsernameVariable] = username,
                    [AdminAccountSeeder.PasswordVariable] = Password,
                })
                .Build();

            await scope.ServiceProvider.GetRequiredService<AdminAccountSeeder>().SeedAsync(configuration);
        }

        var login = await factory.CreateClient()
            .PostAsJsonAsync("/auth/login", new CredentialsRequest(username, Password));

        login.EnsureSuccessStatusCode();

        var session = (await login.Content.ReadFromJsonAsync<SessionResponse>())!;

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.SessionToken);

        return client;
    }
}
