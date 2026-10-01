namespace WardlineAI.Maui.Services;

public static class ModeLabels
{
    public const string Problem = "Имам проблем";
    public const string Parent = "Аз съм родител";
    public const string Friend = "Приятел";

    public static string For(AppMode mode) => mode switch
    {
        AppMode.Problem => Problem,
        AppMode.Parent => Parent,
        AppMode.Friend => Friend,
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown mode."),
    };
}
