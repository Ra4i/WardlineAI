namespace WardlineAI.Maui.Services.Disclaimer;

public sealed class DevicePreferencesDisclaimerConsentStore : IDisclaimerConsentStore
{
    private const string Key = "wardlineai.disclaimer.accepted";

    public bool HasAccepted => Microsoft.Maui.Storage.Preferences.Default.Get(Key, false);

    public void MarkAccepted() => Microsoft.Maui.Storage.Preferences.Default.Set(Key, true);
}
