namespace WardlineAI.Maui.Services;

public static class ModeLabels
{
    public const string Problem = "Имам проблем";
    public const string Parent = "Аз съм родител";

    public static string For(AppMode mode) => mode switch
    {
        AppMode.Problem => Problem,
        AppMode.Parent => Parent,
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown mode."),
    };
}
