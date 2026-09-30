
namespace WardlineAI.Maui.Tests;

public class PickerGuardTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Binding_the_loaded_mode_is_not_a_change(int index)
    {
        Assert.False(PickerGuard.IsGenuineModeChange(index, stored: null, binding: true, out _));
    }

    [Fact]
    public void Binding_the_loaded_language_is_not_a_change()
    {
        Assert.False(PickerGuard.IsGenuineLanguageChange(0, stored: null, binding: true, out _));
    }

    [Theory]
    [InlineData(AppMode.Problem)]
    [InlineData(AppMode.Parent)]
    [InlineData(AppMode.Friend)]
    public void Reselecting_the_mode_already_stored_is_not_a_change(AppMode stored)
    {
        Assert.False(
            PickerGuard.IsGenuineModeChange(AppModes.IndexOf(stored), stored, binding: false, out _));
    }

    [Theory]
    [InlineData(Languages.Bulgarian)]
    [InlineData(Languages.English)]
    public void Reselecting_the_language_already_stored_is_not_a_change(string stored)
    {
        Assert.False(
            PickerGuard.IsGenuineLanguageChange(
                Languages.IndexOf(stored), stored, binding: false, out _));
    }

    [Fact]
    public void Nothing_selected_is_not_a_change()
    {
        Assert.False(PickerGuard.IsGenuineModeChange(-1, stored: null, binding: false, out _));
        Assert.False(PickerGuard.IsGenuineLanguageChange(-1, stored: null, binding: false, out _));
    }

    [Fact]
    public void An_index_past_the_end_is_refused_rather_than_throwing()
    {
        Assert.False(
            PickerGuard.IsGenuineModeChange(AppModes.All.Count, stored: null, binding: false, out _));

        Assert.False(
            PickerGuard.IsGenuineLanguageChange(Languages.All.Count, stored: null, binding: false, out _));
    }

    [Theory]
    [InlineData(AppMode.Problem, AppMode.Parent)]
    [InlineData(AppMode.Problem, AppMode.Friend)]
    [InlineData(AppMode.Parent, AppMode.Problem)]
    [InlineData(AppMode.Parent, AppMode.Friend)]
    [InlineData(AppMode.Friend, AppMode.Problem)]
    [InlineData(AppMode.Friend, AppMode.Parent)]
    public void Picking_a_different_mode_is_a_change(AppMode stored, AppMode picked)
    {
        Assert.True(
            PickerGuard.IsGenuineModeChange(
                AppModes.IndexOf(picked), stored, binding: false, out var actual));

        Assert.Equal(picked, actual);
    }

    [Theory]
    [InlineData(AppMode.Problem)]
    [InlineData(AppMode.Parent)]
    [InlineData(AppMode.Friend)]
    public void Choosing_a_mode_for_the_first_time_is_a_change(AppMode picked)
    {
        Assert.True(
            PickerGuard.IsGenuineModeChange(
                AppModes.IndexOf(picked), stored: null, binding: false, out var actual));

        Assert.Equal(picked, actual);
    }

    [Fact]
    public void Picking_a_different_language_is_a_change()
    {
        Assert.True(
            PickerGuard.IsGenuineLanguageChange(
                Languages.IndexOf(Languages.English),
                Languages.Bulgarian,
                binding: false,
                out var actual));

        Assert.Equal(Languages.English, actual);
    }

    [Theory]
    [InlineData(AppMode.Problem)]
    [InlineData(AppMode.Parent)]
    [InlineData(AppMode.Friend)]
    public void The_mode_handed_back_is_the_one_the_selected_row_is_labelled_with(AppMode picked)
    {
        var index = AppModes.IndexOf(picked);
        var rows = AppModes.All.Select(ModeLabels.For).ToList();

        Assert.True(PickerGuard.IsGenuineModeChange(index, stored: null, binding: false, out var actual));
        Assert.Equal(ModeLabels.For(actual), rows[index], StringComparer.Ordinal);
    }
}
