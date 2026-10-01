namespace WardlineAI.Maui.Tests;

public class GamificationPanelTests
{
    [Fact]
    public void The_empty_state_shows_the_bulgarian_fallback_text()
    {
        var panel = new GamificationPanel();

        Assert.Equal(GamificationLabels.EmptyState, panel.Message);
    }
}
