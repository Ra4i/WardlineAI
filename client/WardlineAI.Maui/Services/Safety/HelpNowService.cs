namespace WardlineAI.Maui.Services.Safety;

public enum HelpTextOutcome
{
    // The SMS composer opened with the text and a link to where the person is.
    Composed,

    // The composer opened with the text only: the location permission was denied
    // or no position could be read. The screen says so.
    ComposedWithoutLocation,

    // The device has no SMS composer.
    Unavailable,
}

// "Help now": call or text a trusted contact from the phone's own apps.
// WardlineAI sends nothing and stores nothing here. The location is read once,
// when the person taps Text, and goes only into the text they then send.
public sealed class HelpNowService(IGeolocationProvider geolocation, IHelpActions actions)
{
    public Task<bool> CallAsync(TrustedContact contact) =>
        actions.CallAsync(HelpNowMessage.DialableNumber(contact.PhoneNumber));

    public async Task<HelpTextOutcome> TextAsync(TrustedContact contact, CancellationToken cancellationToken = default)
    {
        GeoPosition? position = null;

        if (await geolocation.RequestPermissionAsync())
        {
            position = await geolocation.GetCurrentLocationAsync(cancellationToken);
        }

        var composed = await actions.ComposeTextAsync(
            HelpNowMessage.DialableNumber(contact.PhoneNumber), HelpNowMessage.Build(position));

        return !composed
            ? HelpTextOutcome.Unavailable
            : position is null ? HelpTextOutcome.ComposedWithoutLocation : HelpTextOutcome.Composed;
    }
}
