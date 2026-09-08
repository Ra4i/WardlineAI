namespace WardlineAI.Maui.Pages.Privacy;

// What is and is not collected, and the one destructive action this app
// offers — TASK-031. Every claim on this screen is built from
// docs/privacy-audit.md, not written separately from it — see
// PrivacyLabels for why.
//
// Built in code rather than XAML, the same reasoning every other pushed
// detail screen gives: nothing here changes state beyond the delete
// button's own busy/failed states, so bindings would be more machinery
// than the screen needs.
public sealed class PrivacyPage : ContentPage
{
    private readonly ProfileService _profile;
    private readonly VerticalStackLayout _actionArea = new() { Spacing = 12 };

    private bool _busy;

    public PrivacyPage(ProfileService profile)
    {
        _profile = profile;

        Title = PrivacyLabels.Title;
        Shell.SetNavBarIsVisible(this, true);

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                // Clears the floating SOS button, which sits over every page.
                Padding = new Thickness(24, 24, 24, 112),
                Spacing = 24,
                Children =
                {
                    Section(
                        PrivacyLabels.CollectedHeading,
                        PrivacyLabels.AccountExplanation,
                        PrivacyLabels.ContentExplanation,
                        PrivacyLabels.TrustedContactExplanation),
                    Section(
                        PrivacyLabels.NotCollectedHeading,
                        PrivacyLabels.NoDeviceTracking,
                        PrivacyLabels.NoAnalytics,
                        PrivacyLabels.NoIpRetention,
                        PrivacyLabels.AiServiceExplanation),
                    Section(PrivacyLabels.DeleteHeading, PrivacyLabels.DeleteExplanation),
                    _actionArea,
                },
            },
        };

        ShowDeleteButton();
    }

    private static VerticalStackLayout Section(string heading, params string[] paragraphs)
    {
        var section = new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                new Label { Text = heading, FontSize = 17, FontAttributes = FontAttributes.Bold },
            },
        };

        foreach (var paragraph in paragraphs)
        {
            section.Add(new Label { Text = paragraph, FontSize = 15, Opacity = 0.9 });
        }

        return section;
    }

    private void ShowDeleteButton() =>
        Show(new Button
        {
            Text = PrivacyLabels.DeleteButton,
            AutomationId = "privacy:delete",
            Command = new Command(async () => await ConfirmAndDeleteAsync()),
        });

    private async Task ConfirmAndDeleteAsync()
    {
        if (_busy)
        {
            return;
        }

        var confirmed = await DisplayAlertAsync(
            PrivacyLabels.DeleteConfirmTitle,
            PrivacyLabels.DeleteConfirmMessage,
            PrivacyLabels.DeleteConfirmAccept,
            PrivacyLabels.DeleteConfirmCancel);

        if (!confirmed)
        {
            return;
        }

        _busy = true;
        Show(new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Center });

        try
        {
            await _profile.DeleteAccountAsync();

            // The account is gone; nothing left on this page's own stack —
            // Settings, this screen — is still meaningful to go back to.
            // GoAsync resolves this as the absolute form on its own, since
            // Startup is a declared route, which is what replaces the whole
            // stack rather than leaving them reachable behind it.
            //
            // No local session-clearing here: the token this request just
            // used is rejected by the API from this point on, and
            // SessionService already replaces a rejected token with a fresh
            // one the moment StartupPage asks it for one — the same
            // self-healing path a signing-key rotation goes through.
            if (!await AppNavigator.GoAsync(AppRoutes.Startup))
            {
                _busy = false;
                ShowDeleteButton();
            }
        }
        catch (Exception)
        {
            _busy = false;
            ShowDeleteFailed();
        }
    }

    private void ShowDeleteFailed() =>
        Show(
            new Label
            {
                Text = PrivacyLabels.DeleteFailed,
                FontSize = 15,
                HorizontalTextAlignment = TextAlignment.Center,
            },
            new Button
            {
                Text = PrivacyLabels.Retry,
                AutomationId = "privacy:retry",
                Command = new Command(async () => await ConfirmAndDeleteAsync()),
            });

    private void Show(params IView[] children)
    {
        _actionArea.Clear();

        foreach (var child in children)
        {
            _actionArea.Add(child);
        }
    }
}
