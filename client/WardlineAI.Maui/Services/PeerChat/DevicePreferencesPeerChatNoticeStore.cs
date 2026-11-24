namespace WardlineAI.Maui.Services.PeerChat;

public sealed class DevicePreferencesPeerChatNoticeStore : IPeerChatNoticeStore
{
    // Its own key: neither the app-wide disclaimer nor the trusted contacts
    // consent stands in for this one. v1: change the number if the notice's
    // meaning changes, so it is shown again once.
    private const string Key = "wardlineai.peer_chat.notice.v1";

    public bool HasAcknowledged => Microsoft.Maui.Storage.Preferences.Default.Get(Key, false);

    public void MarkAcknowledged() => Microsoft.Maui.Storage.Preferences.Default.Set(Key, true);
}
