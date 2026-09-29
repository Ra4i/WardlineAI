namespace WardlineAI.Maui.Tests;

// Friend-mode chat has no persona or flow of its own yet, and no owning
// task to credit for one — see FriendChatPanel's own header.
public class FriendChatPanelTests
{
    [Fact]
    public void The_empty_state_shows_the_bulgarian_fallback_text()
    {
        var panel = new FriendChatPanel();

        Assert.Equal(FriendChatLabels.EmptyState, panel.Message);
    }
}
