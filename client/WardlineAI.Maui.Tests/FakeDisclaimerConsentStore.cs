namespace WardlineAI.Maui.Tests;

public sealed class FakeDisclaimerConsentStore(bool accepted = false) : IDisclaimerConsentStore
{
    public bool HasAccepted { get; private set; } = accepted;

    public void MarkAccepted() => HasAccepted = true;
}
