namespace WardlineAI.Maui.Services.Disclaimer;

public interface IDisclaimerConsentStore
{
    bool HasAccepted { get; }

    void MarkAccepted();
}
