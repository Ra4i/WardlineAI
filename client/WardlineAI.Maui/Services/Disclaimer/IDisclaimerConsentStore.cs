namespace WardlineAI.Maui.Services.Disclaimer;

// Whether this device has ever accepted the platform disclaimer — see
// StartupRouter, which checks this before anything else on every launch and
// sends someone to DisclaimerPage until it is true.
//
// Split from its implementation the same way IConsentStore is from
// DevicePreferencesConsentStore: Microsoft.Maui-free so StartupRouter's use
// of it stays testable off a device, with the concrete storage — Preferences,
// not SecureStorage, since "has this screen been shown" carries no personal
// content — in DevicePreferencesDisclaimerConsentStore.
public interface IDisclaimerConsentStore
{
    bool HasAccepted { get; }

    void MarkAccepted();
}
