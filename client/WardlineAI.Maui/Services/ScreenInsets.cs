namespace WardlineAI.Maui.Services;

// The floating SOS button (App.xaml, SosOverlayTemplate) is drawn over every
// page: 56 tall with a 24 margin under it, so it covers the bottom 80 of the
// screen. A scrolling page leaves this much empty room under its last item, so
// that item can always be scrolled clear of the button.
public static class ScreenInsets
{
    public const double SosButtonHeight = 56;

    public const double SosButtonBottomMargin = 24;

    // The room the button takes, and the least a page may leave.
    public const double SosButtonFootprint = SosButtonHeight + SosButtonBottomMargin;

    // What pages actually use: the footprint plus room to breathe.
    public const double SosBottom = 120;
}
