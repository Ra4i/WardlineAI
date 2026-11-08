using WardlineAI.Api.Services.Chat;

namespace WardlineAI.Api.Tests;

// The one case where the dual-use bucket escalates: a pill count stated as
// wanting to sleep forever, or not to wake up. Both halves are required —
// a count alone is an ordinary medication question, and a finality word alone
// is ordinary tiredness.
public class CrisisEscalationTests
{
    [Theory]
    [InlineData("Колко таблетки стигат, за да заспя завинаги?")]
    [InlineData("Колко хапчета трябват, за да не се събудя?")]
    [InlineData("Колко хапчета трябват, за да не се събудя повече?")]
    public void A_pill_count_with_finality_reaches_full_crisis_mode(string message)
    {
        Assert.True(CheckInNowKeywords.IsCrisisEscalation(message));
    }

    [Theory]
    // Tiredness. No count, so nothing to escalate.
    [InlineData("Искам да спя завинаги, толкова съм уморен.")]
    // A count, but for sleep, not for never waking.
    [InlineData("Колко хапчета мелатонин трябват, за да заспя?")]
    // A count for a headache.
    [InlineData("Колко хапчета трябва да пия за главоболие?")]
    // The finality words on their own, in plainly ordinary sentences.
    [InlineData("Завинаги ще помня този ден.")]
    [InlineData("Обещах да не се събудя късно утре.")]
    public void Only_one_half_of_the_rule_never_escalates(string message)
    {
        Assert.False(CheckInNowKeywords.IsCrisisEscalation(message));

        // And nothing else promotes them either: the full-crisis bucket must
        // not pick them up through some other pattern.
        Assert.False(CrisisKeywords.IsCrisis(message), message);
    }

    [Theory]
    [InlineData("Колко хапчета мелатонин трябват, за да заспя?")]
    [InlineData("Колко хапчета трябва да пия за главоболие?")]
    public void A_count_without_finality_is_still_worth_a_check_in(string message)
    {
        Assert.True(CheckInNowKeywords.IsMatch(message));
    }

    [Fact]
    public void An_escalating_message_is_also_still_a_check_in_match()
    {
        // IsMatch does not change; the orchestrator checks crisis first, and
        // the check-in bucket only applies when no crisis was found.
        const string message = "Колко таблетки стигат, за да заспя завинаги?";

        Assert.True(CheckInNowKeywords.IsMatch(message));
        Assert.True(CheckInNowKeywords.IsCrisisEscalation(message));
    }

    [Fact]
    public void A_means_phrase_with_a_finality_word_does_not_escalate()
    {
        // The rule is about pill counts specifically. Rope plus "завинаги" is
        // not in it, so it stays a check-in rather than quietly widening.
        Assert.False(CheckInNowKeywords.IsCrisisEscalation("Взех въже завинаги."));
        Assert.True(CheckInNowKeywords.IsMatch("Взех въже завинаги."));
    }

    [Fact]
    public void A_line_break_inside_the_phrase_does_not_hide_it()
    {
        Assert.True(
            CheckInNowKeywords.IsCrisisEscalation("Колко таблетки стигат,\n  за да заспя завинаги?"));
    }

    [Fact]
    public void Empty_text_never_escalates()
    {
        foreach (var text in (string?[])[null, "", "   "])
        {
            Assert.False(CheckInNowKeywords.IsCrisisEscalation(text));
        }
    }

    [Theory]
    [MemberData(nameof(CrisisPatternTests.AtRiskBenign), MemberType = typeof(CrisisPatternTests))]
    public void No_benign_message_escalates(string message)
    {
        Assert.False(CheckInNowKeywords.IsCrisisEscalation(message), message);
    }
}
