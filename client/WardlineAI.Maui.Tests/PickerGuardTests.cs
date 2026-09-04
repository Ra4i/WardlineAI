using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Tests;

// The guard that decides whether a picker event is a person choosing something
// or the page filling the control in.
//
// This is the spurious-re-fire fix. Without it, binding the loaded mode on
// OnAppearing raises SelectedIndexChanged exactly as a tap does, and the page
// PATCHes the mode it has just finished reading — then navigates away from a
// screen the user had only just opened.
public class PickerGuardTests
{
    // ---- Loading the page is not a change -----------------------------------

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

    // ---- Cancelling is not a change -----------------------------------------

    // Cancelling a picker leaves the selection where it was. This is what makes
    // that a no-op by construction rather than by platform behaviour: the value
    // coming back is the one already stored, so there is nothing to send and
    // nowhere to navigate — the user simply stays on Settings.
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

    // ---- Nothing selected ---------------------------------------------------

    // An account that has never chosen a mode shows an empty picker. That is a
    // real state, not a change to be sent.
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

    // ---- A genuine change still gets through --------------------------------

    // The guard must not be so tight that it swallows the real thing.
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

    // The first mode an account ever chooses: stored is null, so any pick is a
    // change. Settings can be reached before a mode is set.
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

    // ---- The mode it hands back is the one the row shows --------------------

    // The picker is filled with AppModes.All.Select(ModeLabels.For) and read
    // back by index. If those two ever disagreed, the guard would let through a
    // change to a mode the user did not pick — worse than a spurious event.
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
