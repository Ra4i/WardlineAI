namespace WardlineAI.Maui.Services.PeerChat;

// Whether this device has already shown the person the one-time notice for the
// parents' chat. Kept apart from the app-wide disclaimer and from the trusted
// contacts consent: agreeing to one says nothing about the others.
public interface IPeerChatNoticeStore
{
    bool HasAcknowledged { get; }

    void MarkAcknowledged();
}
