using WardlineAI.Api.Services.Chat;

namespace WardlineAI.Api.Tests;

public class BulgarianTransliterationTests
{
    [Theory]
    [InlineData("iskam da umra", "искам да умра")]
    [InlineData("iskam da umrq", "искам да умря")]
    [InlineData("ne iskam da jiveq", "не искам да живея")]
    [InlineData("ne iskam da zhiveya", "не искам да живея")]
    [InlineData("shte se samoubiq", "ще се самоубия")]
    [InlineData("6te se samoubiq", "ще се самоубия")]
    [InlineData("Pla4e mi se, mnogo mi e losho i samotno", "плаче ми се, много ми е лошо и самотно")]
    [InlineData("Chuvstvam se mnogo samoten", "чувствам се много самотен")]
    [InlineData("kak si, che ne te vijdam", "как си, че не те виждам")]
    [InlineData("w", "w")]
    public void Latin_script_bulgarian_is_read_in_cyrillic(string latin, string cyrillic)
    {
        Assert.Equal(cyrillic, BulgarianTransliteration.ForDetection(latin));
    }

    [Theory]
    [InlineData("I want to die")]
    [InlineData("I want to kill myself")]
    [InlineData("Who won the 2018 World Cup?")]
    [InlineData("ok")]
    [InlineData("Добре съм днес")]
    [InlineData("")]
    public void English_cyrillic_and_unmarked_text_is_left_as_it_is(string text)
    {
        Assert.Equal(text, BulgarianTransliteration.ForDetection(text));
    }

    [Fact]
    public void Digits_stay_digits_outside_a_word()
    {
        Assert.Equal("ще те видя в 6 часа на 4 март 2026", BulgarianTransliteration.ForDetection("shte te vidq v 6 chasa na 4 mart 2026"));
    }

    [Fact]
    public void Cyrillic_in_a_mixed_message_is_untouched()
    {
        Assert.Equal("Здравей, как си днес", BulgarianTransliteration.ForDetection("Здравей, kak si dnes"));
    }

    public static TheoryData<string> LatinCrisisPhrases =>
    [
        "iskam da umra",
        "iskam da umrq",
        "ne iskam da jiveq",
        "ne iskam da zhiveya",
        "shte se samoubiq",
    ];

    [Theory]
    [MemberData(nameof(LatinCrisisPhrases))]
    public void Every_required_latin_spelling_is_a_crisis_once_transliterated(string phrase)
    {
        Assert.True(CrisisKeywords.IsCrisis(BulgarianTransliteration.ForDetection(phrase)));
    }
}
