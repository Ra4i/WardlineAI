using WardlineAI.Maui.Controls;
using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Pages;

// All three dashboards. They differ only in the mode they are built for —
// DashboardPresenter turns that into a card set — so there is one page here and
// three one-line subclasses, which is what keeps "reuse one card component"
// true rather than aspirational.
public abstract class DashboardPage : ContentPage
{
    private readonly ProfileService _profile;
    private readonly DashboardPresenter _presenter;
    private readonly VerticalStackLayout _cards = new() { Spacing = 12 };

    // /profile is read once per launch, not on every return to this tab: the
    // mode cannot change without going through Settings, which rebuilds nothing
    // here that a re-read would fix.
    private bool _loaded;

    // These pages are singletons, so a tab switch away and back re-enters
    // OnAppearing while a slow request is still in flight — _loaded is not set
    // until it returns. Without this, that second pass issues a duplicate
    // /profile request and races the first to the same card.
    private bool _loading;

    protected DashboardPage(AppMode mode, ProfileService profile)
    {
        _profile = profile;
        _presenter = new DashboardPresenter(mode);

        // The nav bar names the mode, so the three are distinguishable at a
        // glance even where their card sets overlap.
        Title = ModeLabels.For(mode);

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                // The generous bottom padding clears the floating SOS button,
                // which sits over the bottom-right corner of every page in the
                // app and would otherwise cover the last card.
                Padding = new Thickness(16, 16, 16, 112),
                Children = { _cards },
            },
        };

        Render();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (!_loaded)
        {
            await LoadAsync();
        }
    }

    private async Task LoadAsync()
    {
        // Both callers can arrive during a load: OnAppearing on a return to the
        // tab, and the retry button of a card left over from a previous failure.
        // Checked and set on the UI thread, which is the only thread either
        // caller runs on.
        if (_loading)
        {
            return;
        }

        _loading = true;

        _presenter.Loading();
        Render();

        try
        {
            // The one real call a dashboard can make today. A mode is always
            // stored by the time a dashboard is on screen, but if the API
            // somehow says otherwise, show what it said, not what we assumed.
            _presenter.Show(await _profile.GetModeAsync() ?? _presenter.Mode);
            _loaded = true;
        }
        catch (Exception)
        {
            // Not a blank screen and not a dialog: the card that failed says so
            // and offers a retry, and every other card on the page still works.
            _presenter.Failed();
        }
        finally
        {
            _loading = false;
        }

        Render();
    }

    private void Render()
    {
        _cards.Clear();

        foreach (var card in _presenter.Cards)
        {
            _cards.Add(new DashboardCardView(card, OnCardAction));
        }
    }

    private Task OnCardAction(DashboardCard card) =>
        card.CanRetry ? LoadAsync() : AppNavigator.GoAsync(card.ActionRoute);
}

public sealed class ProblemDashboardPage(ProfileService profile)
    : DashboardPage(AppMode.Problem, profile);

public sealed class ParentDashboardPage(ProfileService profile)
    : DashboardPage(AppMode.Parent, profile);

public sealed class FriendDashboardPage(ProfileService profile)
    : DashboardPage(AppMode.Friend, profile);
