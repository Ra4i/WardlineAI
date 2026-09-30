namespace WardlineAI.Maui.Services.Safety;

public interface IConsentStore
{
    bool HasConsented { get; }

    void MarkConsented();
}
