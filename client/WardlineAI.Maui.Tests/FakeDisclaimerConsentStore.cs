namespace WardlineAI.Maui.Tests;

// Stands in for DevicePreferencesDisclaimerConsentStore, which needs
// Microsoft.Maui.Storage and cannot run in this MAUI-free test project — the
// same split FakeSessionStore gives ISessionStore.
public sealed class FakeDisclaimerConsentStore(bool accepted = false) : IDisclaimerConsentStore
{
    public bool HasAccepted { get; private set; } = accepted;

    public void MarkAccepted() => HasAccepted = true;
}
