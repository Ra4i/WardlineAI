using WardlineAI.Maui.Controls;

namespace WardlineAI.Maui.Pages.Privacy;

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
                Padding = new Thickness(16, 16, 16, ScreenInsets.SosBottom),
                Spacing = 24,
                Children =
                {
                    Section(
                        PrivacyLabels.CollectedHeading,
                        PrivacyLabels.AccountExplanation,
                        PrivacyLabels.OptionalAccountExplanation,
                        PrivacyLabels.NoPasswordResetExplanation,
                        PrivacyLabels.ContentExplanation,
                        PrivacyLabels.TrustedContactExplanation,
                        PrivacyLabels.PeerChatExplanation),
                    Section(
                        PrivacyLabels.NotCollectedHeading,
                        PrivacyLabels.NoDeviceTracking,
                        PrivacyLabels.NoAnalytics,
                        PrivacyLabels.NoIpRetention,
                        PrivacyLabels.LoginAttemptsExplanation,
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
                new Label { Text = heading, Style = AppResources.StyleOf("HeadingLabel") },
            },
        };

        foreach (var paragraph in paragraphs)
        {
            section.Add(new Label { Text = paragraph, TextColor = AppResources.ColorOf("TextMuted") });
        }

        return section;
    }

    private void ShowDeleteButton() =>
        Show(new Button
        {
            Text = PrivacyLabels.DeleteButton,
            AutomationId = "privacy:delete",
            Style = AppResources.StyleOf("SecondaryButton"),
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
                HorizontalTextAlignment = TextAlignment.Center,
            },
            new Button
            {
                Text = PrivacyLabels.Retry,
                AutomationId = "privacy:retry",
                Style = AppResources.StyleOf("SecondaryButton"),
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
