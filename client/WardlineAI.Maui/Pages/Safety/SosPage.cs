using WardlineAI.Maui.Controls;

namespace WardlineAI.Maui.Pages.Safety;

// "Help now": behind the SOS button. The person's own trusted contacts first
// (call, or text with where they are), the helplines below. Nothing here talks
// to the WardlineAI server about an alert, and nothing is stored or sent by the
// app: the phone's own dialer and SMS composer do the calling and the texting.
public sealed class SosPage : ContentPage
{
    private readonly CrisisResourcesService _crisisResources;
    private readonly TrustedContactsService _contacts;
    private readonly HelpNowService _helpNow;
    private readonly VerticalStackLayout _contactsBody = new() { Spacing = 12 };
    private readonly VerticalStackLayout _body = new() { Spacing = 16 };
    private readonly Border _note = new() { IsVisible = false };

    public SosPage(CrisisResourcesService crisisResources, TrustedContactsService contacts, HelpNowService helpNow)
    {
        _crisisResources = crisisResources;
        _contacts = contacts;
        _helpNow = helpNow;

        Title = SafetyLabels.HelpNowTitle;
        Shell.SetNavBarIsVisible(this, true);

        ControlTemplate = null;

        // The helplines are drawn at once from the bundled copy; the contacts
        // arrive from the account when they load.
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(24, 24, 24, ScreenInsets.SosBottom),
                Spacing = 20,
                Children =
                {
                    Header(),
                    _note,
                    Heading(SafetyLabels.HelpNowContactsHeading),
                    _contactsBody,
                    Heading(SafetyLabels.HelpNowHelplinesHeading),
                    new Label { Text = SafetyLabels.HelpNowHelplinesIntro, TextColor = AppResources.ColorOf("TextMuted") },
                    _body,
                },
            },
        };

        Render(CrisisResourcesService.BundledFallback);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

        _ = RefreshCrisisResourcesAsync();
        _ = LoadContactsAsync();
    }

    private async Task RefreshCrisisResourcesAsync()
    {
        Render(await _crisisResources.GetAsync());
    }

    private async Task LoadContactsAsync()
    {
        try
        {
            ShowContacts(await _contacts.ListAsync());
        }
        catch (Exception)
        {
            ShowContactsMessage(SafetyLabels.HelpNowContactsFailed, addContact: false);
        }
    }

    private void ShowContacts(IReadOnlyList<TrustedContact> contacts)
    {
        _contactsBody.Clear();

        if (contacts.Count == 0)
        {
            ShowContactsMessage(SafetyLabels.HelpNowNoContacts, addContact: true);

            return;
        }

        foreach (var contact in contacts)
        {
            _contactsBody.Add(ContactCard(contact));
        }

        // The dashboard no longer has a card for this, so this is where a
        // person with contacts goes to change or remove them.
        _contactsBody.Add(ManageContactsButton());
    }

    private static Button ManageContactsButton() => new()
    {
        Text = SafetyLabels.ManageContacts,
        AutomationId = "sos:manage-contacts",
        Style = AppResources.StyleOf("SecondaryButton"),
        Command = new Command(async () => await AppNavigator.GoAsync(AppRoutes.TrustedContacts)),
    };

    private void ShowContactsMessage(string message, bool addContact)
    {
        _contactsBody.Clear();
        _contactsBody.Add(new Label
        {
            Text = message,
            AutomationId = "sos:contacts-message",
            TextColor = AppResources.ColorOf("TextMuted"),
        });

        if (addContact)
        {
            _contactsBody.Add(new Button
            {
                Text = SafetyLabels.AddContact,
                AutomationId = "sos:add-contact",
                Style = AppResources.StyleOf("SecondaryButton"),
                Command = new Command(async () => await AppNavigator.GoAsync(AppRoutes.TrustedContacts)),
            });
        }
    }

    private View ContactCard(TrustedContact contact)
    {
        var actions = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 12,
        };

        actions.Add(
            new Button
            {
                Text = SafetyLabels.CallContact,
                AutomationId = $"sos:contact-call:{contact.Id}",
                MinimumHeightRequest = 56,
                Command = new Command(async () => await CallAsync(contact)),
            },
            0);

        actions.Add(
            new Button
            {
                Text = SafetyLabels.TextContact,
                AutomationId = $"sos:contact-text:{contact.Id}",
                MinimumHeightRequest = 56,
                Command = new Command(async () => await TextAsync(contact)),
            },
            1);

        var details = new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                new Label
                {
                    Text = contact.Name,
                    AutomationId = $"sos:contact-name:{contact.Id}",
                    Style = AppResources.StyleOf("HeadingLabel"),
                },
                new Label { Text = contact.PhoneNumber, TextColor = AppResources.ColorOf("TextMuted") },
            },
        };

        return new Border
        {
            Style = AppResources.StyleOf("Card"),
            Padding = new Thickness(20, 16),
            Content = new VerticalStackLayout { Spacing = 12, Children = { details, actions } },
        };
    }

    private async Task CallAsync(TrustedContact contact)
    {
        ShowNote(await _helpNow.CallAsync(contact) ? null : SafetyLabels.CallUnavailable);
    }

    private async Task TextAsync(TrustedContact contact)
    {
        ShowNote(SafetyLabels.FindingLocation);

        var outcome = await _helpNow.TextAsync(contact);

        ShowNote(outcome switch
        {
            HelpTextOutcome.ComposedWithoutLocation => SafetyLabels.TextWithoutLocation,
            HelpTextOutcome.Unavailable => SafetyLabels.TextUnavailable,
            _ => null,
        });
    }

    private void ShowNote(string? message)
    {
        if (message is null)
        {
            _note.IsVisible = false;

            return;
        }

        _note.Style = AppResources.StyleOf("Card");
        _note.BackgroundColor = AppResources.ColorOf("PrimarySoft");
        _note.Content = new Label
        {
            Text = message,
            AutomationId = "sos:note",
            TextColor = AppResources.ColorOf("Text"),
        };
        _note.IsVisible = true;
    }

    private static Label Heading(string text) =>
        new() { Text = text, Style = AppResources.StyleOf("HeadingLabel") };

    private static VerticalStackLayout Header() => new()
    {
        Spacing = 8,
        Children =
        {
            new Label
            {
                Text = SafetyLabels.HelpNowTitle,
                Style = AppResources.StyleOf("TitleLabel"),
                FontSize = 28,
            },
            new Label
            {
                Text = SafetyLabels.HelpNowIntro,
                TextColor = AppResources.ColorOf("TextMuted"),
            },
        },
    };

    private void Render(IReadOnlyList<CrisisResource> resources)
    {
        _body.Clear();

        foreach (var resource in CrisisResourcesService.Ordered(resources))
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
                Command = new Command(async () => await Dialer.CallAsync(resource.PhoneNumber!)),
            });
        }

        return new Border
        {
            Style = AppResources.StyleOf("Card"),
            Padding = new Thickness(20, 16),
            Content = lines,
        };
    }
}
