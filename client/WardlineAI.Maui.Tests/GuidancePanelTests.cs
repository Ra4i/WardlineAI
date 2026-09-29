namespace WardlineAI.Maui.Tests;

// The Guidance screen (TASK-029) has no content of its own yet — see
// GuidancePanel's own header.
public class GuidancePanelTests
{
    [Fact]
    public void The_empty_state_shows_the_bulgarian_fallback_text()
    {
        var panel = new GuidancePanel();

        Assert.Equal(GuidanceLabels.EmptyState, panel.Message);
    }
}
