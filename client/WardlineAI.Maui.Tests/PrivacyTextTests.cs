namespace WardlineAI.Maui.Tests;

// The privacy screen is the app's own statement about itself, so a feature that
// makes one of its sentences untrue has to change it. Optional accounts did:
// the account paragraph used to say there was nowhere to enter a password.
public class PrivacyTextTests
{
    [Fact]
    public void The_account_paragraph_no_longer_claims_a_password_cannot_be_entered()
    {
        Assert.DoesNotContain("парола", PrivacyLabels.AccountExplanation, StringComparison.Ordinal);
    }

    [Fact]
    public void It_still_says_no_email_or_phone_is_collected()
    {
        Assert.Contains("имейл", PrivacyLabels.AccountExplanation, StringComparison.Ordinal);
        Assert.Contains("телефон", PrivacyLabels.AccountExplanation, StringComparison.Ordinal);
    }

    [Fact]
    public void It_says_the_account_is_optional_and_that_anonymous_use_is_unchanged()
    {
        Assert.Contains("По избор", PrivacyLabels.OptionalAccountExplanation, StringComparison.Ordinal);
        Assert.Contains("доброволно", PrivacyLabels.OptionalAccountExplanation, StringComparison.Ordinal);
    }

    [Fact]
    public void It_says_the_password_is_stored_only_as_a_hash()
    {
        Assert.Contains("хеш", PrivacyLabels.OptionalAccountExplanation, StringComparison.Ordinal);
    }

    [Fact]
    public void It_states_both_halves_of_the_missing_password_reset()
    {
        Assert.Contains(
            "Няма възстановяване на парола",
            PrivacyLabels.NoPasswordResetExplanation,
            StringComparison.Ordinal);

        Assert.Contains("губиш достъпа", PrivacyLabels.NoPasswordResetExplanation, StringComparison.Ordinal);
    }

    // The one thing the brute-force defence keeps, said rather than hidden.
    [Fact]
    public void It_admits_that_failed_attempts_are_counted_in_memory()
    {
        Assert.Contains(
            "неуспешните опити", PrivacyLabels.LoginAttemptsExplanation, StringComparison.Ordinal);

        Assert.Contains("паметта", PrivacyLabels.LoginAttemptsExplanation, StringComparison.Ordinal);
        Assert.Contains("рестарт", PrivacyLabels.LoginAttemptsExplanation, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_new_paragraph_is_bulgarian_and_distinct()
    {
        string[] added =
        [
            PrivacyLabels.OptionalAccountExplanation,
            PrivacyLabels.NoPasswordResetExplanation,
            PrivacyLabels.LoginAttemptsExplanation,
        ];

        Assert.All(added, text => Assert.Contains(text, c => c is >= 'Ѐ' and <= 'ӿ'));
        Assert.Equal(added.Length, added.Distinct(StringComparer.Ordinal).Count());
    }
}
