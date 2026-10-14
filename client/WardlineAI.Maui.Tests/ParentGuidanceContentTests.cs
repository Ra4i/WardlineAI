namespace WardlineAI.Maui.Tests;

public class ParentGuidanceContentTests
{
    private const int MaxBodyWords = 70;

    [Fact]
    public void The_shipped_file_holds_the_five_specified_cards_in_order()
    {
        Assert.Equal(
            [
                "Възможни тревожни сигнали",
                "Как да започнете разговора",
                "Какво да избягвате да казвате",
                "Кога да потърсите специалист",
                "Къде да получите помощ сега",
            ],
            Shipped().Cards.Select(card => card.Title));
    }

    [Fact]
    public void Every_card_body_stays_short()
    {
        Assert.All(Shipped().Cards, card =>
        {
            var words = card.Body.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                .Count(token => token.Any(char.IsLetter));

            Assert.True(words <= MaxBodyWords, $"'{card.Title}' has {words} words.");
        });
    }

    [Fact]
    public void No_shown_text_contains_a_digit_so_no_phone_number_or_statistic_is_invented()
    {
        Assert.All(ShownText(Shipped()), text => Assert.DoesNotContain(text, char.IsDigit));
    }

    [Fact]
    public void No_shown_text_is_a_no_data_placeholder()
    {
        Assert.All(ShownText(Shipped()), text =>
        {
            Assert.DoesNotContain(DashboardCard.NoDataYet, text, StringComparison.Ordinal);
            Assert.NotEqual(GuidanceLabels.EmptyState, text);
        });
    }

    [Fact]
    public void Only_the_help_now_card_has_an_action_and_it_opens_sos()
    {
        var cards = Shipped().Cards;

        Assert.All(cards.SkipLast(1), card => Assert.Null(card.ActionRoute));
        Assert.Equal(AppRoutes.Sos, cards[^1].ActionRoute);
        Assert.False(string.IsNullOrWhiteSpace(cards[^1].ActionLabel));
    }

    [Fact]
    public void The_parent_guidance_tab_is_a_known_route()
    {
        Assert.True(AppRoutes.IsKnown(AppRoutes.Tab(AppMode.Parent, Screen.Guidance)));
    }

    [Theory]
    [InlineData("""{ "cards": [] }""")]
    [InlineData("""{ "cards": [ { "title": "Заглавие", "body": "" } ] }""")]
    [InlineData("""{ "cards": [ { "title": "", "body": "Текст" } ] }""")]
    [InlineData("""{ "cards": [ { "title": "Заглавие", "body": "Текст", "actionLabel": "Към SOS" } ] }""")]
    [InlineData("""{ "cards": [ { "title": "Заглавие", "body": "Текст", "actionRoute": "sos" } ] }""")]
    [InlineData("""{ "cards": [ { "title": "Заглавие", "body": "Текст", "actionLabel": "Отвори", "actionRoute": "nowhere" } ] }""")]
    public void A_file_that_would_draw_a_broken_card_is_refused(string json)
    {
        Assert.Throws<InvalidDataException>(() => GuidanceContent.Parse(json));
    }

    private static GuidanceContent Shipped()
    {
        var path = Path.Combine(AppContext.BaseDirectory, GuidanceContent.ParentFile);

        Assert.True(File.Exists(path), $"{GuidanceContent.ParentFile} was not copied to {path}.");

        return GuidanceContent.Parse(File.ReadAllText(path));
    }

    private static IEnumerable<string> ShownText(GuidanceContent content) =>
    [
        .. content.Intro is null ? [] : new[] { content.Intro },
        .. content.Cards.SelectMany(card => new[] { card.Title, card.Body, card.ActionLabel ?? string.Empty }),
    ];
}
