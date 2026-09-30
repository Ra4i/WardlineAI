namespace WardlineAI.Maui.Services.Safety;

public sealed class DevicePreferencesConsentStore : IConsentStore
{
    private const string Key = "wardlineai.trusted_contacts.consent";

    public bool HasConsented => Microsoft.Maui.Storage.Preferences.Default.Get(Key, false);

    public void MarkConsented() => Microsoft.Maui.Storage.Preferences.Default.Set(Key, true);
}
