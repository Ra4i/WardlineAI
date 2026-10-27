using WardlineAI.Api.Services.Chat;
using WardlineAI.Maui.Services.Diary;

namespace WardlineAI.Api.Tests;

// The chat context passes on only preset diary tags, so the backend's list
// must be exactly the chips the client offers (linked in as source).
public class DiaryTagPresetsDriftTests
{
    [Fact]
    public void Trigger_presets_match_the_client()
    {
        Assert.Equal(DiaryLabels.TriggerPresets, DiaryTagPresets.Triggers);
    }

    [Fact]
    public void Helped_presets_match_the_client()
    {
        Assert.Equal(DiaryLabels.HelpedPresets, DiaryTagPresets.Helped);
    }

    [Theory]
    [InlineData("«стрес» се появява в 4 от 10 записа.", true)]
    [InlineData("«разходка» ти е помагало 3 пъти.", true)]
    [InlineData("В петък желанието за употреба е по-силно.", true)]
    [InlineData("«онзи тип от квартала» се появява в 4 от 10 записа.", false)]
    public void An_insight_passes_only_when_every_quoted_tag_is_a_preset(string statement, bool passes)
    {
        Assert.Equal(passes, DiaryTagPresets.QuotesOnlyPresets(statement));
    }
}
