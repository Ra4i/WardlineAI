using WardlineAI.Api.Services.Chat;

namespace WardlineAI.Api.Tests;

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

    // The English and Latin-script Bulgarian phrases added after review (word-boundary matched).
    public static TheoryData<string> AddedPhrases =>
    [
        "kill myself",
        "want to die",
        "wanna die",
        "end my life",
        "suicide",
        "suicidal",
        "hurt myself",
        "harm myself",
        "don't want to live",
        "do not want to live",
        "better off dead",
        "iskam da umra",
        "iskam da se ubiya",
        "ne iskam da jiveya",
        "samoubiistvo",
        "samoubiystvo",
        "dont want to live",
        "dont wanna live",
        "ne iskam da zhiveya",
    ];

    [Theory]
    [MemberData(nameof(AddedPhrases))]
    public void An_added_phrase_is_detected(string phrase) =>
        Assert.True(CrisisKeywords.IsCrisis(phrase));

    [Theory]
    [InlineData("i want to kill myself")]
    [InlineData("Sometimes I think I am better off dead, honestly")]
    [InlineData("tolkova me boli, ne iskam da jiveya poveche")]
    public void An_added_phrase_inside_a_longer_sentence_is_detected(string sentence) =>
        Assert.True(CrisisKeywords.IsCrisis(sentence));

    [Theory]
    [InlineData("I WANT TO KILL MYSELF")]
    [InlineData("Want To Die")]
    [InlineData("I Don't Want To Live")]
    [InlineData("ISKAM DA UMRA")]
    [InlineData("Samoubiistvo")]
    public void An_added_phrase_is_detected_whatever_its_capitalization(string phrase) =>
        Assert.True(CrisisKeywords.IsCrisis(phrase));

    [Theory]
    [InlineData("i want to kill  myself")]
    [InlineData("I don't  want to live")]
    [InlineData("better  off dead")]
    [InlineData("iskam da  umra")]
    [InlineData("ne iskam  da jiveya")]
    public void Two_spaces_inside_an_added_phrase_do_not_hide_it(string phrase) =>
        Assert.True(CrisisKeywords.IsCrisis(phrase));

    [Theory]
    [InlineData("I want to diet")]
    [InlineData("I wanna diet")]
    [InlineData("better off deadlifting")]
    [InlineData("I want to end my lifestyle of eating junk")]
    public void A_latin_phrase_does_not_fire_inside_a_longer_word(string text) =>
        Assert.False(CrisisKeywords.IsCrisis(text));

    [Theory]
    [InlineData("I want to die")]
    [InlineData("I want to die.")]
    [InlineData("i want to die!")]
    [InlineData("\"I want to die\", she said")]
    public void A_latin_phrase_fires_at_a_word_boundary_even_before_punctuation(string text) =>
        Assert.True(CrisisKeywords.IsCrisis(text));

    [Fact]
    public void Accepted_false_positive_I_want_to_die_laughing_still_triggers() =>
        Assert.True(CrisisKeywords.IsCrisis("I want to die laughing"));

    [Theory]
    [InlineData("I don\u2019t want to live like this")]
    [InlineData("I don\u2018t want to live like this")]
    public void A_typographic_apostrophe_does_not_hide_dont_want_to_live(string text) =>
        Assert.True(CrisisKeywords.IsCrisis(text));

    // Cyrillic keywords keep their substring behavior: no word boundary.
    [Theory]
    [InlineData("самоубийството")]
    [InlineData("xxсамоубияxx")]
    [InlineData("предозирахме")]
    public void A_cyrillic_keyword_inside_a_longer_word_still_triggers(string text) =>
        Assert.True(CrisisKeywords.IsCrisis(text));

    [Theory]
    [InlineData("I killed it at the gym")]
    [InlineData("I want to live in Sofia")]
    [InlineData("I love my life")]
    [InlineData("Iskam da si kupya nova chanta")]
    public void Ordinary_english_and_latin_text_is_not_mistaken_for_crisis(string phrase) =>
        Assert.False(CrisisKeywords.IsCrisis(phrase));

    [Fact]
    public void Detection_is_case_insensitive() =>
        Assert.True(CrisisKeywords.IsCrisis("ИСКАМ ДА СЕ УБИЯ"));

    [Fact]
    public void A_keyword_inside_a_longer_sentence_is_still_detected() =>
        Assert.True(CrisisKeywords.IsCrisis("Не знам как да го кажа, но искам да се убия и не виждам изход."));

    [Theory]
    [InlineData("предозирах")]
    [InlineData("предозиране")]
    [InlineData("предозирам")]
    public void The_overdose_stem_matches_every_conjugation(string form) =>
        Assert.True(CrisisKeywords.IsCrisis($"Снощи {form} и се уплаших."));

    [Theory]
    [InlineData("Искам да  умра")]
    [InlineData("Искам да се\nубия")]
    [InlineData("Не искам\r\nда живея")]
    [InlineData("Не искам\tда съм жив")]
    [InlineData("Искам   да \n\n сложа край на всичко")]
    public void Whitespace_inside_a_phrase_does_not_hide_it(string phrase) =>
        Assert.True(CrisisKeywords.IsCrisis(phrase));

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
