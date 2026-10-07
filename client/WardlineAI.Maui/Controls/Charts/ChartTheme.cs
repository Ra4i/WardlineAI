namespace WardlineAI.Maui.Controls.Charts;

// Chart colours come from the design tokens in App.xaml, so they follow any palette change.
public static class ChartTheme
{
    public static Color Accent => AppResources.ColorOf("Primary");
    public static Color Muted => AppResources.ColorOf("Border");
}
