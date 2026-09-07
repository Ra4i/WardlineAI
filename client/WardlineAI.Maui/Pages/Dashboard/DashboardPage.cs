using WardlineAI.Maui.Controls;
using WardlineAI.Maui.Services.Progress;

namespace WardlineAI.Maui.Pages.Dashboard;

// All three dashboards. They differ only in the mode they are built for —
// DashboardPresenter turns that into a card set — so there is one page here and
// three one-line subclasses, which is what keeps "reuse one card component"
// true rather than aspirational.
public abstract class DashboardPage : ContentPage
{
    private readonly ProfileService _profile;
    private readonly ActionPlanService _plans;
    private readonly ProgressService _progress;
    private readonly RiskPredictionService _riskPredictions;
    private readonly DashboardPresenter _presenter;
    private readonly VerticalStackLayout _cards = new() { Spacing = 12 };

    // These pages are singletons, so a tab switch away and back re-enters
    // OnAppearing while a slow request is still in flight. Without this guard
    // that second pass issues a duplicate /profile request and races the first
    // to the same card.
    private bool _loading;

    protected DashboardPage(
        AppMode mode,
        ProfileService profile,
        ActionPlanService plans,
        ProgressService progress,
        RiskPredictionService riskPredictions)
    {
        _profile = profile;
        _plans = plans;
        _progress = progress;
        _riskPredictions = riskPredictions;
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

    // /profile is re-read every time the dashboard appears, not once per
    // launch. These pages are singletons, so a cached first answer would
    // outlive the thing it describes: changing mode in Settings and coming back
    // would find this page still showing the mode the user has just left.
    //
    // It is one small request against a screen the user is looking at, and the
    // card it feeds says "loading" while it is in flight — a stale persona is
    // the more expensive of the two.
    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await LoadAsync();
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
            // A mode is always stored by the time a dashboard is on screen, but
            // if the API somehow says otherwise, show what it said, not what we
            // assumed.
            _presenter.Show(await _profile.GetModeAsync() ?? _presenter.Mode);
        }
        catch (Exception)
        {
            // Not a blank screen and not a dialog: the card that failed says so
            // and offers a retry, and every other card on the page still works.
            _presenter.Failed();
        }

        // Separately from the mode, and only where there is a card for it. Two
        // endpoints, two independent answers: a plan that will not load is no
        // reason to leave the mode card blank, or the other way round.
        //
        // Every failure here lands on the same empty state as "no plan yet",
        // because to the reader they are the same fact — see ShowNextStep.
        if (_presenter.NextStep is not null)
        {
            try
            {
                _presenter.ShowNextStep(await _plans.GetCurrentAsync());
            }
            catch (Exception)
            {
                _presenter.ShowNextStep(null);
            }
        }

        // A third, independent answer, same treatment: a streak that will not
        // load says nothing about the plan or the mode.
        if (_presenter.Streak is not null)
        {
            try
            {
                var progress = await _progress.GetAsync();

                _presenter.ShowStreak(ProgressCalculations.StreakDays(progress.Snapshots));
            }
            catch (Exception)
            {
                _presenter.ShowStreak(null);
            }
        }

        // A fourth, independent answer: a forecast that will not load says
        // nothing about the plan, the streak or the mode, the same as every
        // other card here.
        if (_presenter.RiskPrediction is not null)
        {
            try
            {
                _presenter.ShowRiskPrediction(await _riskPredictions.GetAsync());
            }
            catch (Exception)
            {
                _presenter.ShowRiskPrediction(null);
            }
        }

        _loading = false;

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

public sealed class ProblemDashboardPage(
    ProfileService profile, ActionPlanService plans, ProgressService progress, RiskPredictionService riskPredictions)
    : DashboardPage(AppMode.Problem, profile, plans, progress, riskPredictions);

public sealed class ParentDashboardPage(
    ProfileService profile, ActionPlanService plans, ProgressService progress, RiskPredictionService riskPredictions)
    : DashboardPage(AppMode.Parent, profile, plans, progress, riskPredictions);

public sealed class FriendDashboardPage(
    ProfileService profile, ActionPlanService plans, ProgressService progress, RiskPredictionService riskPredictions)
    : DashboardPage(AppMode.Friend, profile, plans, progress, riskPredictions);
