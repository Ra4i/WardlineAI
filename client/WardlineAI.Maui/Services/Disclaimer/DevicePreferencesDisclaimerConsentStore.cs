namespace WardlineAI.Maui.Services.Disclaimer;

// Fully qualified: WardlineAI.Maui.Services.Preferences (the settings
// feature's namespace, brought in by FeatureUsings) shadows the bare
// "Preferences" name that would otherwise resolve to Microsoft.Maui.Storage —
// the same reasoning DevicePreferencesConsentStore gives.
public sealed class DevicePreferencesDisclaimerConsentStore : IDisclaimerConsentStore
{
    private const string Key = "wardlineai.disclaimer.accepted";

    public bool HasAccepted => Microsoft.Maui.Storage.Preferences.Default.Get(Key, false);

    public void MarkAccepted() => Microsoft.Maui.Storage.Preferences.Default.Set(Key, true);
}
