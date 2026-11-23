namespace WardlineAI.Maui.Services.Safety;

public sealed class DevicePreferencesConsentStore : IConsentStore
{
    // v2: the consent text changed when alerting left the app, so it is asked again once.
    private const string Key = "wardlineai.trusted_contacts.consent.v2";

    public bool HasConsented => Microsoft.Maui.Storage.Preferences.Default.Get(Key, false);

    public void MarkConsented() => Microsoft.Maui.Storage.Preferences.Default.Set(Key, true);
}
