namespace WardlineAI.Maui.Pages.Safety;

public sealed class TrustedContactsPage : ContentPage
{
    private readonly TrustedContactsService _contacts;
    private readonly IConsentStore _consent;
    private readonly VerticalStackLayout _list = new() { Spacing = 12 };

    private bool _busy;

    public TrustedContactsPage(TrustedContactsService contacts, IConsentStore consent)
    {
        _contacts = contacts;
        _consent = consent;

        Title = SafetyLabels.ContactsTitle;
        Shell.SetNavBarIsVisible(this, true);

        var addButton = new Button
        {
            Text = SafetyLabels.AddContact,
            AutomationId = "trusted-contacts:add",
            Command = new Command(async () => await AddAsync()),
        };

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(24, 24, 24, 112),
                Spacing = 16,
                Children = { addButton, _list },
            },
        };

        ShowLoading();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        ShowLoading();

        try
        {
            ShowContacts(await _contacts.ListAsync());
        }
        catch (Exception)
        {
            ShowError();
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task AddAsync()
    {
        var consentRoute = TrustedContactsFlow.RouteBeforeAdding(_consent.HasConsented);

        if (consentRoute is not null)
        {
            await AppNavigator.GoAsync(consentRoute);
            return;
        }

        if (await PromptForContactAsync(existing: null) is not { } input)
        {
            return;
        }

        try
        {
            await _contacts.CreateAsync(input);
            await LoadAsync();
        }
        catch (Exception)
        {
            await DisplayAlertAsync(SafetyLabels.ContactsTitle, SafetyLabels.SaveFailed, SafetyLabels.Cancel);
        }
    }

    private async Task EditAsync(TrustedContact contact)
    {
        if (await PromptForContactAsync(contact) is not { } input)
        {
            return;
        }

        try
        {
            await _contacts.UpdateAsync(contact.Id, input);
            await LoadAsync();
        }
        catch (Exception)
        {
            await DisplayAlertAsync(SafetyLabels.ContactsTitle, SafetyLabels.SaveFailed, SafetyLabels.Cancel);
        }
    }

    private async Task DeleteAsync(TrustedContact contact)
    {
        var confirmed = await DisplayAlertAsync(
            SafetyLabels.DeleteContact, contact.Name, SafetyLabels.DeleteContact, SafetyLabels.Cancel);

        if (!confirmed)
        {
            return;
        }

        try
        {
            await _contacts.DeleteAsync(contact.Id);
            await LoadAsync();
        }
        catch (Exception)
        {
            await DisplayAlertAsync(SafetyLabels.ContactsTitle, SafetyLabels.DeleteFailed, SafetyLabels.Cancel);
        }
    }

    private async Task<TrustedContactInput?> PromptForContactAsync(TrustedContact? existing)
    {
        var name = await DisplayPromptAsync(
            SafetyLabels.ContactsTitle, SafetyLabels.NamePrompt, initialValue: existing?.Name);

        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var phoneNumber = await DisplayPromptAsync(
            SafetyLabels.ContactsTitle, SafetyLabels.PhonePrompt,
            initialValue: existing?.PhoneNumber, keyboard: Keyboard.Telephone);

        if (string.IsNullOrWhiteSpace(phoneNumber))
        {
            return null;
        }

        var email = await DisplayPromptAsync(
            SafetyLabels.ContactsTitle, SafetyLabels.EmailPrompt,
            initialValue: existing?.Email, keyboard: Keyboard.Email);

        var relationship = await DisplayPromptAsync(
            SafetyLabels.ContactsTitle, SafetyLabels.RelationshipPrompt, initialValue: existing?.Relationship);

        return new TrustedContactInput(
            name.Trim(), phoneNumber.Trim(), email?.Trim(), relationship?.Trim(), existing?.Priority);
    }

    private void ShowLoading() =>
        Show(new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Center });

    private void ShowError() =>
        Show(
            new Label
            {
                Text = SafetyLabels.LoadFailed,
                FontSize = 16,
                HorizontalTextAlignment = TextAlignment.Center,
            },
            new Button
            {
                Text = SafetyLabels.Retry,
                AutomationId = "trusted-contacts:retry",
                HorizontalOptions = LayoutOptions.Center,
                Command = new Command(async () => await LoadAsync()),
            });

    private void ShowContacts(IReadOnlyList<TrustedContact> contacts)
    {
        if (contacts.Count == 0)
        {
            Show(new Label
            {
                Text = SafetyLabels.NoContacts,
                FontSize = 16,
                HorizontalTextAlignment = TextAlignment.Center,
            });

            return;
        }

        Show([.. contacts.Select(ContactCard)]);
    }

    private View ContactCard(TrustedContact contact)
    {
        var details = new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                new Label
                {
                    Text = contact.Name,
                    AutomationId = $"trusted-contacts:name:{contact.Id}",
                    FontSize = 17,
                    FontAttributes = FontAttributes.Bold,
                },
                new Label { Text = contact.PhoneNumber, FontSize = 14, Opacity = 0.85 },
            },
        };

        if (!string.IsNullOrWhiteSpace(contact.Relationship))
        {
            details.Add(new Label { Text = contact.Relationship, FontSize = 13, Opacity = 0.7 });
        }

        var actions = new HorizontalStackLayout
        {
            Spacing = 12,
            Children =
            {
                new Button
                {
                    Text = SafetyLabels.EditContact,
                    AutomationId = $"trusted-contacts:edit:{contact.Id}",
                    Command = new Command(async () => await EditAsync(contact)),
                },
                new Button
                {
                    Text = SafetyLabels.DeleteContact,
                    AutomationId = $"trusted-contacts:delete:{contact.Id}",
                    Command = new Command(async () => await DeleteAsync(contact)),
                },
            },
        };

        return new Border
        {
            Padding = new Thickness(16),
            StrokeThickness = 1,
            Stroke = Color.FromArgb("#40808080"),
            Content = new VerticalStackLayout { Spacing = 8, Children = { details, actions } },
        };
    }

    private void Show(params IView[] children)
    {
        _list.Clear();

        foreach (var child in children)
        {
            _list.Add(child);
        }
    }
}
