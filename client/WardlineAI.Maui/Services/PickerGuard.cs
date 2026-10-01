namespace WardlineAI.Maui.Services;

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
