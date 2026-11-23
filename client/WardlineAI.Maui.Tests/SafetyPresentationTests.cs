namespace WardlineAI.Maui.Tests;

public class SafetyPresentationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_name_is_required(string? name)
    {
        Assert.Equal(SafetyLabels.NameRequired, TrustedContactValidation.NameError(name));
    }

    [Fact]
    public void A_filled_in_name_is_accepted()
    {
        Assert.Null(TrustedContactValidation.NameError("Мама"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void A_phone_number_is_required(string? phone)
    {
        Assert.Equal(SafetyLabels.PhoneRequired, TrustedContactValidation.PhoneError(phone));
    }

    [Theory]
    [InlineData("0000")]
    [InlineData("+359 88 000 0000")]
    [InlineData("(02) 000-000")]
    public void Ordinary_phone_formats_are_accepted(string phone)
    {
        Assert.Null(TrustedContactValidation.PhoneError(phone));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("+ - ()")]
    [InlineData("0888 call me")]
    public void A_phone_number_with_letters_or_no_digits_is_rejected(string phone)
    {
        Assert.Equal(SafetyLabels.PhoneInvalid, TrustedContactValidation.PhoneError(phone));
    }

    // The consent says three things and nothing more.
    [Fact]
    public void The_consent_body_is_exactly_its_three_sentences()
    {
        Assert.Equal(
            SafetyLabels.ConsentSendsNothingItem + " " + SafetyLabels.ConsentYouChooseItem + " " + SafetyLabels.ConsentLocationItem,
            SafetyLabels.ConsentBody);
    }

    [Fact]
    public void The_consent_says_nothing_is_sent_and_that_the_person_chooses()
    {
        Assert.Equal("WardlineAI не изпраща нищо на контактите ти.", SafetyLabels.ConsentSendsNothingItem);
        Assert.Equal("Ти избираш кога да им се обадиш или да им пишеш.", SafetyLabels.ConsentYouChooseItem);
        Assert.Contains("само в текста, който сам(а) изпращаш", SafetyLabels.ConsentLocationItem, StringComparison.Ordinal);
    }

    // No sentence the app shows about contacts may promise an alert, a
    // notification or an email: the app sends none.
    [Fact]
    public void No_safety_or_privacy_text_promises_an_alert_or_an_email()
    {
        string[] shown =
        [
            SafetyLabels.NoContactsHint, SafetyLabels.DeleteBody, SafetyLabels.ConsentBody,
            SafetyLabels.HelpNowIntro, SafetyLabels.HelpNowNoContacts, SafetyLabels.TextWithoutLocation,
            PrivacyLabels.TrustedContactExplanation,
        ];

        string[] forbidden = ["уведом", "известие", "имейл", "e-mail", "email", "автоматично", "ще получат"];

        foreach (var text in shown)
        {
            foreach (var phrase in forbidden)
            {
                Assert.DoesNotContain(phrase, text, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Fact]
    public void The_privacy_text_states_the_same_three_things()
    {
        Assert.Contains("не изпраща нищо на контактите ти", PrivacyLabels.TrustedContactExplanation, StringComparison.Ordinal);
        Assert.Contains("ти решаваш кога да им се обадиш или да им пишеш", PrivacyLabels.TrustedContactExplanation, StringComparison.Ordinal);
        Assert.Contains("само в текста, който сам(а) изпращаш", PrivacyLabels.TrustedContactExplanation, StringComparison.Ordinal);
    }
}
