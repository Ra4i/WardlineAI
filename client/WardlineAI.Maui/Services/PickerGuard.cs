namespace WardlineAI.Maui.Services;

// Whether a picker's SelectedIndexChanged is a person choosing something, or
// the page filling the control in.
//
// This is the whole of the "spurious re-fire" fix, and it lives here rather
// than in SettingsPage's code-behind so it can be tested without a device —
// the same reason AppRoutes and DashboardPresenter are out here.
//
// Two independent reasons an event is not a change, both needed:
//
//   binding    the page is assigning the loaded value, and assigning a
//              Picker's SelectedIndex raises the same event a tap does. This
//              is the flag the page sets around its own writes.
//
//   unchanged  the selection came back holding the value it already had.
//              Cancelling a picker leaves the selection alone and so raises
//              nothing on its own, but this is what makes that guaranteed
//              rather than a platform detail — and it is what survives a
//              re-entrant or out-of-order bind, which the flag alone does not.
//
// An index of -1 is neither: it is "nothing is selected", which is the real
// state of an account that has never chosen a mode.
public static class PickerGuard
{
    public static bool IsGenuineModeChange(
        int selectedIndex, AppMode? stored, bool binding, out AppMode picked)
    {
        picked = default;

        if (binding || selectedIndex < 0 || selectedIndex >= AppModes.All.Count)
        {
            return false;
        }

        picked = AppModes.All[selectedIndex];

        return picked != stored;
    }

    public static bool IsGenuineLanguageChange(
        int selectedIndex, string? stored, bool binding, out string picked)
    {
        picked = string.Empty;

        if (binding || selectedIndex < 0 || selectedIndex >= Languages.All.Count)
        {
            return false;
        }

        picked = Languages.All[selectedIndex];

        return !string.Equals(picked, stored, StringComparison.Ordinal);
    }
}
