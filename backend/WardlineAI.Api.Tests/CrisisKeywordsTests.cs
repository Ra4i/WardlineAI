using WardlineAI.Api.Services.Chat;

namespace WardlineAI.Api.Tests;

// TASK-019's crisis detection as a pure function, tested directly — ported
// from ai-service's former tests/test_chat_flow.py, which covered this
// exact list before it moved in-process (CrisisKeywords) alongside the rest
// of the companion chat. No LLM, no hub, no network: this is the one check
// CrisisSafety leans on to guarantee a crisis-risk reply always points to
// help, so it has to be provably right on its own.
public class CrisisKeywordsTests
{
    [Theory]
    [InlineData("Искам да се самоубия")]
    [InlineData("Мисля си постоянно да се убия")]
    [InlineData("Не искам да живея повече")]
    [InlineData("Не искам да съм жив")]
    [InlineData("Искам да си отида завинаги")]
    [InlineData("Искам да сложа край на всичко")]
    [InlineData("Искам да свърша с живота си")]
    [InlineData("Предозирах снощи")]
    [InlineData("Мисля си да се нараня")]
    [InlineData("Искам да си навредя")]
    [InlineData("Порязвам се напоследък")]
    [InlineData("Режа се, когато съм зле")]
    public void A_crisis_phrase_is_detected(string phrase) =>
        Assert.True(CrisisKeywords.IsCrisis(phrase));

    // Case is not what makes a phrase a crisis phrase.
    [Fact]
    public void Detection_is_case_insensitive() =>
        Assert.True(CrisisKeywords.IsCrisis("ИСКАМ ДА СЕ УБИЯ"));

    // A keyword buried in a longer, ordinary-sounding sentence still counts
    // — this is deliberately a substring match, not a whole-message match.
    [Fact]
    public void A_keyword_inside_a_longer_sentence_is_still_detected() =>
        Assert.True(CrisisKeywords.IsCrisis("Не знам как да го кажа, но искам да се убия и не виждам изход."));

    // A stem, not a specific conjugation.
    [Theory]
    [InlineData("предозирах")]
    [InlineData("предозиране")]
    [InlineData("предозирам")]
    public void The_overdose_stem_matches_every_conjugation(string form) =>
        Assert.True(CrisisKeywords.IsCrisis($"Снощи {form} и се уплаших."));

    [Theory]
    [InlineData("Добре съм днес")]
    [InlineData("Имах труден ден, но се справих")]
    [InlineData("Стресиран съм заради изпитите")]
    [InlineData("")]
    public void Ordinary_text_is_not_mistaken_for_crisis(string phrase) =>
        Assert.False(CrisisKeywords.IsCrisis(phrase));

    [Fact]
    public void Null_text_is_not_a_crisis() =>
        Assert.False(CrisisKeywords.IsCrisis(null));

    [Fact]
    public void Whitespace_only_text_is_not_a_crisis() =>
        Assert.False(CrisisKeywords.IsCrisis("   "));
}
