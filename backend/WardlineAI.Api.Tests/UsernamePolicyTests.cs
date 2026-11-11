using System.Text;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Tests;

public class UsernamePolicyTests
{
    private static readonly AccountOptions Defaults = new();

    // --- normalization -----------------------------------------------------------

    [Theory]
    [InlineData("Ivan", "ivan")]
    [InlineData("IVAN", "ivan")]
    [InlineData("iVaN", "ivan")]
    [InlineData("  ivan  ", "ivan")]
    [InlineData("\tivan\n", "ivan")]
    [InlineData("Иван", "иван")]
    [InlineData("ИВАН", "иван")]
    [InlineData("  Иван  ", "иван")]
    [InlineData("iv.an_1-2", "iv.an_1-2")]
    public void Case_and_surrounding_whitespace_never_make_a_different_username(
        string typed, string expected)
    {
        Assert.True(TryNormalize(typed, out var display, out var normalized, out _));

        Assert.Equal(expected, normalized, StringComparer.Ordinal);

        // The display form keeps the case that was typed, trimmed.
        Assert.Equal(typed.Trim(), display, StringComparer.Ordinal);
    }

    [Fact]
    public void Two_spellings_of_the_same_name_normalize_to_one_value()
    {
        Assert.True(TryNormalize("Иван", out _, out var first, out _));
        Assert.True(TryNormalize("  иВАн ", out _, out var second, out _));

        Assert.Equal(first, second, StringComparer.Ordinal);
    }

    // The same letter written as a base plus a combining accent, and as a single
    // precomposed code point, is one username.
    [Fact]
    public void A_decomposed_and_a_precomposed_spelling_normalize_to_the_same_value()
    {
        const string precomposed = "André";          // é
        const string decomposed = "André";          // e + combining acute

        Assert.NotEqual(precomposed, decomposed, StringComparer.Ordinal);

        // Both are rejected (é is not in the allowed set), which is the point
        // worth pinning: whichever way it is typed, the answer is the same.
        Assert.False(TryNormalize(precomposed, out _, out _, out _));
        Assert.False(TryNormalize(decomposed, out _, out _, out _));

        // Normalization itself still agrees on them.
        Assert.Equal(
            UsernamePolicy.Normalize(precomposed),
            UsernamePolicy.Normalize(decomposed),
            StringComparer.Ordinal);
    }

    [Fact]
    public void Normalization_leaves_its_result_in_composed_form()
    {
        var normalized = UsernamePolicy.Normalize("Ivań");

        Assert.True(normalized.IsNormalized(NormalizationForm.FormC));
    }

    // --- what is accepted --------------------------------------------------------

    [Theory]
    [InlineData("ivan")]
    [InlineData("Иван")]
    [InlineData("ivan123")]
    [InlineData("иван123")]
    [InlineData("i.v.a.n")]
    [InlineData("ivan_petrov")]
    [InlineData("ivan-petrov")]
    [InlineData("Иван_Петров-1")]
    [InlineData("abc")]
    public void A_name_of_letters_digits_and_the_three_separators_is_accepted(string username)
    {
        Assert.True(TryNormalize(username, out _, out _, out var problem), problem);
    }

    [Theory]
    [InlineData("", "empty")]
    [InlineData("   ", "whitespace only")]
    [InlineData(null, "null")]
    [InlineData("ab", "too short")]
    [InlineData("ivan petrov", "an inner space")]
    [InlineData("ivan@example.com", "an at sign")]
    [InlineData("ivan!", "punctuation")]
    [InlineData("ivan+1", "a plus")]
    [InlineData("ivan/petrov", "a slash")]
    [InlineData("iv\u0000an", "a null character")]
    [InlineData("iv​an", "a zero-width space")]
    [InlineData("ivané", "a letter outside the allowed blocks")]
    [InlineData("中文", "another script")]
    [InlineData("😀abc", "an emoji")]
    [InlineData("...", "nothing but separators")]
    [InlineData("___", "nothing but separators")]
    [InlineData("-.-", "nothing but separators")]
    public void Anything_else_is_refused_with_a_reason(string? username, string why)
    {
        Assert.False(TryNormalize(username, out _, out _, out var problem), why);

        Assert.False(string.IsNullOrWhiteSpace(problem));

        // The reason describes the rule in Bulgarian, and says nothing about
        // whether any name is taken.
        Assert.Contains(problem!, character => character is >= 'Ѐ' and <= 'ӿ');
        Assert.DoesNotContain("заето", problem, StringComparison.Ordinal);
    }

    [Fact]
    public void A_name_longer_than_the_column_is_refused_whatever_configuration_says()
    {
        var tooLong = new string('a', UsernamePolicy.MaxStoredLength + 1);

        Assert.False(
            UsernamePolicy.TryNormalize(
                tooLong,
                minLength: 3,
                // Even asked for a wider maximum than the column has.
                maxLength: UsernamePolicy.MaxStoredLength + 100,
                out _,
                out _,
                out _));
    }

    [Fact]
    public void A_name_exactly_the_column_width_is_accepted()
    {
        var atLimit = new string('a', UsernamePolicy.MaxStoredLength);

        Assert.True(TryNormalize(atLimit, out _, out var normalized, out var problem), problem);
        Assert.Equal(UsernamePolicy.MaxStoredLength, normalized.Length);
    }

    [Fact]
    public void The_configured_maximum_cannot_exceed_the_column_width()
    {
        Assert.True(Defaults.MaxUsernameLength <= UsernamePolicy.MaxStoredLength);
    }

    [Fact]
    public void A_cyrillic_name_at_the_limit_fits_the_column_as_stored()
    {
        // Cyrillic is two bytes in UTF-8 but one char each, and the column is
        // counted in characters.
        var atLimit = new string('и', UsernamePolicy.MaxStoredLength);

        Assert.True(TryNormalize(atLimit, out var display, out var normalized, out var problem), problem);
        Assert.True(display.Length <= UsernamePolicy.MaxStoredLength);
        Assert.True(normalized.Length <= UsernamePolicy.MaxStoredLength);
    }

    private static bool TryNormalize(
        string? username, out string display, out string normalized, out string? problem) =>
        UsernamePolicy.TryNormalize(
            username,
            Defaults.MinUsernameLength,
            Defaults.MaxUsernameLength,
            out display,
            out normalized,
            out problem);
}

public class PasswordPolicyTests
{
    private static readonly AccountOptions Defaults = new();

    [Theory]
    [InlineData("12345678")]
    [InlineData("password")]
    [InlineData("        ")]
    [InlineData("  pass  ")]
    [InlineData("парола123")]
    public void Eight_characters_is_enough_whatever_they_are(string password)
    {
        Assert.True(IsAcceptable(password, out var problem), problem);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1234567")]
    [InlineData("       ")]
    public void Anything_shorter_than_eight_is_refused(string? password)
    {
        Assert.False(IsAcceptable(password, out var problem));
        Assert.False(string.IsNullOrWhiteSpace(problem));
    }

    [Fact]
    public void A_hundred_and_twenty_eight_is_the_most_and_one_more_is_refused()
    {
        Assert.True(IsAcceptable(new string('a', 128), out _));
        Assert.False(IsAcceptable(new string('a', 129), out _));
    }

    [Fact]
    public void There_are_no_composition_rules()
    {
        Assert.True(IsAcceptable("aaaaaaaa", out _));
        Assert.True(IsAcceptable("съвсем обикновена парола", out _));
    }

    [Fact]
    public void The_policy_is_the_one_the_brief_asks_for()
    {
        Assert.Equal(8, Defaults.MinPasswordLength);
        Assert.Equal(128, Defaults.MaxPasswordLength);
    }

    [Fact]
    public void A_refusal_never_repeats_the_password_back()
    {
        const string password = "short";

        Assert.False(IsAcceptable(password, out var problem));
        Assert.DoesNotContain(password, problem!, StringComparison.Ordinal);
    }

    private static bool IsAcceptable(string? password, out string? problem) =>
        PasswordPolicy.IsAcceptable(
            password, Defaults.MinPasswordLength, Defaults.MaxPasswordLength, out problem);
}
