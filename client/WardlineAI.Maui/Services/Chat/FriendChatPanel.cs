namespace WardlineAI.Maui.Services.Chat;

// What the friend-mode chat placeholder says — the same arrangement as
// GamificationPanel, and for the same reason: which sentence someone sees is
// logic, not layout, and belongs somewhere a test can reach without a
// device. Free of Microsoft.Maui types so the test project links it in
// directly.
public sealed class FriendChatPanel
{
    public string? Message { get; private set; } = FriendChatLabels.EmptyState;
}
