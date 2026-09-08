namespace WardlineAI.Maui.Tests;

// TASK-022's own verification line, stated as a unit test rather than only a
// manual check: the consent screen appears before the first contact can be
// saved, and only then.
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
