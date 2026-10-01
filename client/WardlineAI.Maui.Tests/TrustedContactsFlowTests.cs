namespace WardlineAI.Maui.Tests;

public class TrustedContactsFlowTests
{
    [Fact]
    public void Someone_who_has_never_consented_is_sent_to_the_consent_screen_first()
    {
        Assert.Equal(AppRoutes.TrustedContactConsent, TrustedContactsFlow.RouteBeforeAdding(hasConsented: false));
    }

    [Fact]
    public void Someone_who_has_already_consented_goes_straight_to_the_form()
    {
        Assert.Null(TrustedContactsFlow.RouteBeforeAdding(hasConsented: true));
    }
}
