using WardlineAI.Maui.Controls;

namespace WardlineAI.Maui.Pages.Safety;

public sealed class SosPage : ContentPage
{
    private readonly CrisisResourcesService _crisisResources;
    private readonly SosEventsService _sosEvents;
    private readonly VerticalStackLayout _body = new() { Spacing = 16 };
    private readonly Border _alertStatus = new() { IsVisible = false };

    public SosPage(CrisisResourcesService crisisResources, SosEventsService sosEvents)
    {
        _crisisResources = crisisResources;
        _sosEvents = sosEvents;

        Title = ScreenLabels.Sos;
        Shell.SetNavBarIsVisible(this, true);

        ControlTemplate = null;

        // The resources come first and are drawn at once from the bundled copy; the
        // alert status, if any, always sits below them.
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(24),
                Spacing = 20,
                Children = { Header(), _body, _alertStatus },
            },
        };

        Render(CrisisResourcesService.BundledFallback);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

        _ = RefreshCrisisResourcesAsync();
        _ = LogTriggerAsync();
    }

    private async Task RefreshCrisisResourcesAsync()
    {
        Render(await _crisisResources.GetAsync());
    }

    private async Task LogTriggerAsync() => ShowAlertStatus(SosAlertStatus.For(await _sosEvents.TriggerAsync()));

    private void ShowAlertStatus(string? message)
    {
        if (message is null)
        {
            _alertStatus.IsVisible = false;

            return;
        }

        _alertStatus.Style = AppResources.StyleOf("Card");
        _alertStatus.BackgroundColor = AppResources.ColorOf("PrimarySoft");
        _alertStatus.Content = new Label
        {
            Text = message,
            AutomationId = "sos:alert-status",
            TextColor = AppResources.ColorOf("Text"),
        };
        _alertStatus.IsVisible = true;
    }

    private static VerticalStackLayout Header() => new()
    {
        Spacing = 8,
        Children =
        {
            new Label
            {
                Text = "Спешна помощ",
                Style = AppResources.StyleOf("TitleLabel"),
                FontSize = 28,
            },
            new Label
            {
                Text = "Обади се на едно от следните, или на спешния номер за твоята страна.",
                TextColor = AppResources.ColorOf("TextMuted"),
            },
        },
    };

    private void Render(IReadOnlyList<CrisisResource> resources)
    {
        _body.Clear();

        // The Bulgarian number comes first; OrderBy is stable, so the rest keep their order.
        foreach (var resource in resources.OrderBy(resource => resource.Region == "BG" ? 0 : 1))
        {
            _body.Add(ResourceCard(resource));
        }
    }

    private static View ResourceCard(CrisisResource resource)
    {
        var lines = new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                new Label
                {
                    Text = resource.Name,
                    AutomationId = $"sos:name:{resource.Id}",
                    Style = AppResources.StyleOf("HeadingLabel"),
                },
            },
        };

        if (!string.IsNullOrWhiteSpace(resource.Description))
        {
            lines.Add(new Label { Text = resource.Description, TextColor = AppResources.ColorOf("TextMuted") });
        }

        if (!string.IsNullOrWhiteSpace(resource.PhoneNumber))
        {
            lines.Add(new Button
            {
                Text = $"Обади се: {resource.PhoneNumber}",
                AutomationId = $"sos:call:{resource.Id}",
                FontSize = 20,
                MinimumHeightRequest = 64,
                Margin = new Thickness(0, 4, 0, 0),
                Command = new Command(async () => await CallAsync(resource.PhoneNumber!)),
            });
        }

        return new Border
        {
            Style = AppResources.StyleOf("Card"),
            Padding = new Thickness(20, 16),
            Content = lines,
        };
    }

    private static async Task CallAsync(string phoneNumber)
    {
        try
        {
            await Launcher.Default.OpenAsync(new Uri($"tel:{phoneNumber}"));
        }
        catch (Exception)
        {
        }
    }
}
