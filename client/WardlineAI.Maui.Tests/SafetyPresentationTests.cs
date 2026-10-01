namespace WardlineAI.Maui.Tests;

public class SafetyPresentationTests
{
    private static SosEventResult Result(bool notified, string status) =>
        new("e1", DateTimeOffset.UtcNow, notified, status);

    [Fact]
    public void A_queued_alert_says_the_contact_will_be_notified()
    {
        Assert.Equal(SafetyLabels.SosContactPending, SosAlertStatus.For(Result(false, "pending")));
    }

    [Fact]
    public void A_sent_alert_says_the_contact_was_notified()
    {
        Assert.Equal(SafetyLabels.SosContactNotified, SosAlertStatus.For(Result(true, "sent")));
    }

    [Theory]
    [InlineData("not_applicable")]
    [InlineData("failed")]
    [InlineData("something_new")]
    public void No_message_is_shown_when_there_is_nothing_to_promise(string status)
    {
        Assert.Null(SosAlertStatus.For(Result(false, status)));
    }

    [Fact]
    public void No_message_is_shown_when_the_trigger_got_no_answer()
    {
        Assert.Null(SosAlertStatus.For(null));
    }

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

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("name@example.com")]
    public void The_email_is_optional_and_a_plain_one_is_accepted(string? email)
    {
        Assert.Null(TrustedContactValidation.EmailError(email));
    }

    [Theory]
    [InlineData("name")]
    [InlineData("@example.com")]
    [InlineData("name@")]
    [InlineData("na me@example.com")]
    public void A_malformed_email_is_rejected(string email)
    {
        Assert.Equal(SafetyLabels.EmailInvalid, TrustedContactValidation.EmailError(email));
    }

    [Fact]
    public void The_consent_items_are_the_original_sentences_split_in_two()
    {
        Assert.Equal(
            SafetyLabels.ConsentBody,
            SafetyLabels.ConsentSosItem + " " + SafetyLabels.ConsentLocationItem);
    }
}
