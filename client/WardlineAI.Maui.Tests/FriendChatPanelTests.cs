namespace WardlineAI.Maui.Tests;

public class FriendChatPanelTests
{
    [Fact]
    public void The_empty_state_shows_the_bulgarian_fallback_text()
    {
        var panel = new FriendChatPanel();

        Assert.Equal(FriendChatLabels.EmptyState, panel.Message);
    }
}
