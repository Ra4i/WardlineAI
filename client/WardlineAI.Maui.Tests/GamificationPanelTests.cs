namespace WardlineAI.Maui.Tests;

// The Achievements screen (TASK-028) has no content of its own yet, even
// though TASK-026's own data (points, badges) already exists behind
// GamificationService — see GamificationPanel's own header for why this
// panel is deliberately thinner than DiaryInsightsPanel/ProgressPanel today.
public class GamificationPanelTests
{
    [Fact]
    public void The_empty_state_shows_the_bulgarian_fallback_text()
    {
        var panel = new GamificationPanel();

        Assert.Equal(GamificationLabels.EmptyState, panel.Message);
    }
}
