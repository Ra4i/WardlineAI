namespace WardlineAI.Maui.Services.Education;

// Hands the tapped item from the browsing list to its detail viewer.
// AppNavigator's routes carry no parameters of their own — see AppRoutes and
// RouteRegistrar — so this is the one payload education-item needs that the
// route string cannot carry itself.
//
// Set immediately before navigating, and read once, in the viewer's
// constructor: EducationItemPage is resolved as a fresh transient instance
// per navigation, the same as every other detail page (RouteRegistrar
// registers detail pages transient precisely so a pushed screen can appear
// twice in one stack), so there is no reused instance for a stale value to
// hide in.
public sealed class EducationSelection
{
    public EducationItem? Current { get; private set; }

    public void Select(EducationItem item) => Current = item;
}
