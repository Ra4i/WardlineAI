namespace WardlineAI.Maui.Tests;

public class GuidancePanelTests
{
    [Fact]
    public void The_empty_state_shows_the_bulgarian_fallback_text()
    {
        var panel = new GuidancePanel();

        Assert.Equal(GuidanceLabels.EmptyState, panel.Message);
    }
}
