namespace WardlineAI.Maui.Controls;

// Lookups into the design tokens in App.xaml, for pages that build their UI in C#.
internal static class AppResources
{
    public static Style StyleOf(string key) => (Style)Application.Current!.Resources[key];

    public static Color ColorOf(string key) => (Color)Application.Current!.Resources[key];
}
