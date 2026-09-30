
namespace WardlineAI.Maui.Tests;

public class ModeLabelTests
{
    [Theory]
    [InlineData(AppMode.Problem, "Имам проблем")]
    [InlineData(AppMode.Parent, "Аз съм родител")]
    [InlineData(AppMode.Friend, "Приятел")]
    public void Mode_label_matches_the_spec_exactly(AppMode mode, string expected)
    {
        Assert.Equal(expected, ModeLabels.For(mode), StringComparer.Ordinal);
    }

    [Fact]
    public void Every_mode_has_a_distinct_label()
    {
        var labels = AppModes.All.Select(ModeLabels.For).ToList();

        Assert.Equal(labels.Count, labels.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Labels_survived_the_trip_through_the_source_file_as_cyrillic()
    {
        Assert.All(
            AppModes.All.Select(ModeLabels.For),
            label => Assert.Contains(label, c => c is >= 'Ѐ' and <= 'ӿ'));
    }
}
