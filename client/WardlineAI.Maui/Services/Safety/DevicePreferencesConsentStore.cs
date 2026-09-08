namespace WardlineAI.Maui.Services.Safety;

// Fully qualified: WardlineAI.Maui.Services.Preferences (the settings
// feature's namespace, brought in by FeatureUsings) shadows the bare
// "Preferences" name that would otherwise resolve to Microsoft.Maui.Storage.
public sealed class DevicePreferencesConsentStore : IConsentStore
{
    private const string Key = "wardlineai.trusted_contacts.consent";

    public bool HasConsented => Microsoft.Maui.Storage.Preferences.Default.Get(Key, false);

    public void MarkConsented() => Microsoft.Maui.Storage.Preferences.Default.Set(Key, true);
}
