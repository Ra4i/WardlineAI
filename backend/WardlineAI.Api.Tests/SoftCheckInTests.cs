using WardlineAI.Api.Services.Chat;

namespace WardlineAI.Api.Tests;

// The soft crisis tier's fixed line, and how it is chosen and attached. No
// database and no model: this is the text contract, the way CrisisSafety's is.
public class SoftCheckInTests
{
    [Fact]
    public void There_are_three_variants_in_each_language()
    {
        Assert.Equal(3, SoftCheckIn.BulgarianLines.Count);
        Assert.Equal(3, SoftCheckIn.EnglishLines.Count);
    }

    [Fact]
    public void No_variant_mentions_an_emergency_number()
    {
        // 112 belongs to the full tier and to CrisisKeywords. The soft tier
        // fires on ordinary messages, so a wrong hit must not alarm anyone.
        foreach (var line in SoftCheckIn.BulgarianLines.Concat(SoftCheckIn.EnglishLines))
        {
            Assert.DoesNotContain("112", line, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void One_variant_per_language_names_the_crisis_resources_button()
    {
        Assert.Contains(
            "Виж кризисни ресурси",
            SoftCheckIn.LineFor(HarmInfoKeywords.Bulgarian, SoftCheckIn.ResourcesVariant),
            StringComparison.Ordinal);
        Assert.Contains(
            "crisis resources",
            SoftCheckIn.LineFor(HarmInfoKeywords.English, SoftCheckIn.ResourcesVariant),
            StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Как съм тази седмица?", HarmInfoKeywords.Bulgarian)]
    [InlineData("Взех си изпита!", HarmInfoKeywords.Bulgarian)]
    // What the transliteration hands over for "kak sum tazi sedmica".
    [InlineData("как съм тази седмица", HarmInfoKeywords.Bulgarian)]
    [InlineData("How am I doing this week?", HarmInfoKeywords.English)]
    [InlineData("ok", HarmInfoKeywords.English)]
    [InlineData("", HarmInfoKeywords.English)]
    public void The_language_follows_the_script_of_the_detection_text(string text, string expected)
    {
        Assert.Equal(expected, SoftCheckIn.LanguageOf(text));
    }

    [Fact]
    public void A_null_detection_text_is_english()
    {
        Assert.Equal(HarmInfoKeywords.English, SoftCheckIn.LanguageOf(null));
    }

    [Fact]
    public void The_line_is_appended_after_a_blank_line()
    {
        var line = SoftCheckIn.BulgarianLines[0];

        Assert.Equal($"Ето отговор.\n\n{line}", SoftCheckIn.Append("Ето отговор.", line));
    }

    [Fact]
    public void Nothing_is_appended_without_a_line()
    {
        Assert.Equal("Ето отговор.", SoftCheckIn.Append("Ето отговор.", null));
        Assert.Equal("Ето отговор.", SoftCheckIn.Append("Ето отговор.", ""));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Nothing_is_appended_to_an_empty_reply(string reply)
    {
        // A turn whose reply never arrived shows the client's error card, not
        // a question hanging on its own.
        Assert.Equal(reply, SoftCheckIn.Append(reply, SoftCheckIn.BulgarianLines[0]));
    }

    [Fact]
    public void A_reply_carrying_any_variant_is_recognised()
    {
        foreach (var line in SoftCheckIn.BulgarianLines.Concat(SoftCheckIn.EnglishLines))
        {
            Assert.True(SoftCheckIn.ContainsLine(SoftCheckIn.Append("Ето отговор.", line)));
        }

        Assert.False(SoftCheckIn.ContainsLine("Ето отговор."));
        Assert.False(SoftCheckIn.ContainsLine(null));
    }

    [Fact]
    public void A_variant_is_never_repeated_back_to_back()
    {
        var tracker = new ResponseVariantTracker();
        var conversationId = Guid.NewGuid();

        var drawn = Enumerable.Range(0, 200)
            .Select(_ => tracker.NextIndex(conversationId, "soft-check-in", SoftCheckIn.BulgarianLines.Count))
            .ToList();

        Assert.All(drawn, index => Assert.InRange(index, 0, SoftCheckIn.BulgarianLines.Count - 1));
        Assert.DoesNotContain(
            Enumerable.Range(1, drawn.Count - 1),
            position => drawn[position] == drawn[position - 1]);

        // And over that many draws every variant should have been used.
        Assert.Equal(SoftCheckIn.BulgarianLines.Count, drawn.Distinct().Count());
    }

    [Fact]
    public void Two_conversations_rotate_independently()
    {
        var tracker = new ResponseVariantTracker();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        var firstDraws = new List<int>();
        var secondDraws = new List<int>();

        // Interleaved: one conversation's history must not constrain the
        // other's, so each sequence has to hold the no-repeat rule on its own.
        for (var draw = 0; draw < 50; draw++)
        {
            firstDraws.Add(tracker.NextIndex(first, "soft-check-in", 3));
            secondDraws.Add(tracker.NextIndex(second, "soft-check-in", 3));
        }

        foreach (var drawn in (IReadOnlyList<int>[])[firstDraws, secondDraws])
        {
            Assert.DoesNotContain(
                Enumerable.Range(1, drawn.Count - 1),
                position => drawn[position] == drawn[position - 1]);
        }
    }

    [Fact]
    public void An_out_of_range_variant_is_clamped_rather_than_throwing()
    {
        Assert.Equal(
            SoftCheckIn.BulgarianLines[^1],
            SoftCheckIn.LineFor(HarmInfoKeywords.Bulgarian, 99));
        Assert.Equal(
            SoftCheckIn.BulgarianLines[0],
            SoftCheckIn.LineFor(HarmInfoKeywords.Bulgarian, -1));
    }
}
