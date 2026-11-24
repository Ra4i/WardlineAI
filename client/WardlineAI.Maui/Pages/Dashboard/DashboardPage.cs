using WardlineAI.Maui.Controls;

namespace WardlineAI.Maui.Pages.Dashboard;

public abstract class DashboardPage : ContentPage
{
    private readonly ProfileService _profile;
    private readonly ActionPlanService _plans;
    private readonly ProgressService _progress;
    private readonly RiskPredictionService _riskPredictions;
    private readonly GamificationService? _gamification;
    private readonly ISeenBadgesStore? _seenBadges;
    private readonly DashboardPresenter _presenter;
    private readonly VerticalStackLayout _cards = new() { Spacing = 16 };

    private bool _loading;

    protected DashboardPage(
        AppMode mode,
        ProfileService profile,
        ActionPlanService plans,
        ProgressService progress,
        RiskPredictionService riskPredictions,
        GamificationService? gamification = null,
        ISeenBadgesStore? seenBadges = null)
    {
        _profile = profile;
        _plans = plans;
        _progress = progress;
        _riskPredictions = riskPredictions;
        _gamification = gamification;
        _seenBadges = seenBadges;
        _presenter = new DashboardPresenter(mode);

        Title = ModeLabels.For(mode);

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(16, 16, 16, ScreenInsets.SosBottom),
                Children = { _cards },
            },
        };

        Render();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (_loading)
        {
            return;
        }

        _loading = true;

        _presenter.Loading();
        Render();

        try
        {
            var profile = await _profile.GetAsync();

            _presenter.ApplyPeerChatAvailability(profile.PeerChatEnabled);
            _presenter.Show(profile.Mode ?? _presenter.Mode);
        }
        catch (Exception)
        {
            _presenter.Failed();
        }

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

        if (_presenter.LatestBadge is not null && _gamification is not null)
        {
            List<BadgeAward> badges = [];

            try
            {
                badges = [.. await _gamification.GetBadgesAsync()];
            }
            catch (Exception)
            {
            }

            _presenter.ShowLatestBadge(badges);

            try
            {
                await CelebrateNewBadgesAsync(badges);
            }
            catch (Exception)
            {
            }
        }

        _loading = false;

        Render();
    }

    private async Task CelebrateNewBadgesAsync(IReadOnlyList<BadgeAward> badges)
    {
        if (_seenBadges is null)
        {
            return;
        }

        var newlyEarned = GamificationCelebration.NewlyEarned(_seenBadges.SeenCodes, badges);

        if (newlyEarned.Count == 0)
        {
            return;
        }

        _seenBadges.MarkSeen(newlyEarned.Select(badge => badge.Code));

        foreach (var badge in newlyEarned)
        {
            await DisplayAlertAsync("Нова значка!", badge.Name, "Супер");
        }
    }

    private void Render()
    {
        _cards.Clear();

        foreach (var card in _presenter.DisplayOrder)
        {
            _cards.Add(new DashboardCardView(card, OnCardAction, isPrimary: card == _presenter.Primary && !card.CanRetry));
        }
    }

    private Task OnCardAction(DashboardCard card) =>
        card.CanRetry ? LoadAsync() : AppNavigator.GoAsync(card.ActionRoute);
}

public sealed class ProblemDashboardPage(
    ProfileService profile,
    ActionPlanService plans,
    ProgressService progress,
    RiskPredictionService riskPredictions,
    GamificationService gamification,
    ISeenBadgesStore seenBadges)
    : DashboardPage(AppMode.Problem, profile, plans, progress, riskPredictions, gamification, seenBadges);

public sealed class ParentDashboardPage(
    ProfileService profile, ActionPlanService plans, ProgressService progress, RiskPredictionService riskPredictions)
    : DashboardPage(AppMode.Parent, profile, plans, progress, riskPredictions);

public sealed class FriendDashboardPage(
    ProfileService profile, ActionPlanService plans, ProgressService progress, RiskPredictionService riskPredictions)
    : DashboardPage(AppMode.Friend, profile, plans, progress, riskPredictions);
