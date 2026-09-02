namespace WardlineAI.Maui.Services;

// The exact Bulgarian labels from the product spec. Single source of truth:
// the XAML binds to these with x:Static rather than repeating the strings, and
// ModeLabelTests asserts them character by character, so a well-meaning
// "tidy-up" of the wording fails the build instead of shipping.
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
