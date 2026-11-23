namespace WardlineAI.Maui.Tests;

// Designated contacts: what the person is told when Safe Mode cannot be turned
// on without one, and when the server turns it off because the last was deleted.
public class SafeModeContactsTests
{
    [Fact]
    public async Task Turning_on_with_no_contact_is_answered_in_bulgarian_not_with_the_server_english()
    {
        var services = await SignedInAsync();

        var failure = await Assert.ThrowsAsync<SafeModeNeedsContactException>(
            () => services.SafeMode.ActivateAsync([], null));

        var shown = SafeModeMessages.ForFailure(failure);

        Assert.Equal(SafetyLabels.SafeModeNeedsContact, shown);
        Assert.Equal("Добави поне един доверен контакт, за да включиш Безопасен режим.", shown);
        Assert.DoesNotContain("trustedContactId", shown, StringComparison.Ordinal);
        Assert.DoesNotContain("trustedContactId", failure.Message + shown, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Deleting_the_last_designated_contact_gives_a_bulgarian_notice_on_the_next_status_load()
    {
        var services = await SignedInAsync();
        var contact = await CreateContactAsync(services);
        await services.SafeMode.ActivateAsync([contact.Id], 30);

        await services.TrustedContacts.DeleteAsync(contact.Id);

        var status = await services.SafeMode.GetStatusAsync();

        Assert.False(status.IsActive);
        Assert.Equal("contacts_removed", status.Notice);

        var notice = SafeModeMessages.ForNotice(status);

        Assert.Equal(SafetyLabels.SafeModeContactsRemoved, notice);
        Assert.Contains("последния си доверен контакт", notice, StringComparison.Ordinal);
        Assert.Contains("местоположение също е изтрито", notice, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_notice_survives_status_loads_until_it_is_dismissed()
    {
        var (services, api) = await SignedInWithApiAsync();
        var contact = await CreateContactAsync(services);
        await services.SafeMode.ActivateAsync([contact.Id], 30);
        await services.TrustedContacts.DeleteAsync(contact.Id);

        Assert.NotNull(SafeModeMessages.ForNotice(await services.SafeMode.GetStatusAsync()));
        Assert.NotNull(SafeModeMessages.ForNotice(await services.SafeMode.GetStatusAsync()));

        await services.SafeMode.DismissNoticeAsync();

        Assert.Null(SafeModeMessages.ForNotice(await services.SafeMode.GetStatusAsync()));
        Assert.Equal(1, api.NoticeDismissals);
    }

    [Fact]
    public async Task There_is_no_notice_when_nothing_was_turned_off()
    {
        var services = await SignedInAsync();
        var first = await CreateContactAsync(services);
        var second = await CreateContactAsync(services);
        await services.SafeMode.ActivateAsync([first.Id, second.Id], 30);

        await services.TrustedContacts.DeleteAsync(first.Id);

        var status = await services.SafeMode.GetStatusAsync();

        Assert.True(status.IsActive);
        Assert.Null(SafeModeMessages.ForNotice(status));
    }

    [Fact]
    public async Task After_the_last_contact_is_deleted_the_banner_and_location_timer_stop()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        var geolocation = new FakeGeolocationProvider();
        var timer = new SafeModeLocationTimer(geolocation, services.SafeMode, TimeProvider.System);
        var indicator = new SafeModeIndicator();
        var lifecycle = new SafeModeLifecycle(services.SafeMode, timer, indicator);

        var contact = await CreateContactAsync(services);
        await services.SafeMode.ActivateAsync([contact.Id], 30);

        await lifecycle.OnLaunchAsync();

        try
        {
            Assert.True(indicator.IsActive);
            Assert.True(timer.IsRunning);

            await services.TrustedContacts.DeleteAsync(contact.Id);
            await lifecycle.RefreshAsync();

            Assert.False(indicator.IsActive);
            Assert.False(timer.IsRunning);
        }
        finally
        {
            await timer.StopAsync();
        }
    }

    private static async Task<TrustedContact> CreateContactAsync(ClientHarness.Services services) =>
        await services.TrustedContacts.CreateAsync(
            new TrustedContactInput("Contact", "555-0100", null, null, null));

    private static async Task<ClientHarness.Services> SignedInAsync() =>
        (await SignedInWithApiAsync()).Services;

    private static async Task<(ClientHarness.Services Services, FakeSessionApi Api)> SignedInWithApiAsync()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        return (services, harness.Api);
    }
}
