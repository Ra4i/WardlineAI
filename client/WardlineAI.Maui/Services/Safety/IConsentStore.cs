namespace WardlineAI.Maui.Services.Safety;

// Whether the person using this device has ever accepted the trusted-contact
// consent screen. Split from its implementation the way ISessionStore is from
// SecureSessionStore: this interface is Microsoft.Maui-free so
// TrustedContactsFlow's use of it stays testable off a device, and the
// concrete storage — Preferences, not SecureStorage, since "has this screen
// been shown" carries no personal content — lives in
// DevicePreferencesConsentStore.
public interface IConsentStore
{
    bool HasConsented { get; }

    void MarkConsented();
}
