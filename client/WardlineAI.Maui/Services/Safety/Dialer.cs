namespace WardlineAI.Maui.Services.Safety;

// Opens the phone app with the number filled in (MAUI PhoneDialer); the person
// still presses call. A device that cannot dial (a tablet, an emulator without a
// phone app) does nothing.
public static class Dialer
{
    public static Task CallAsync(string phoneNumber)
    {
        TryCall(phoneNumber);

        return Task.CompletedTask;
    }

    public static bool TryCall(string phoneNumber)
    {
        try
        {
            if (!PhoneDialer.Default.IsSupported)
            {
                return false;
            }

            PhoneDialer.Default.Open(phoneNumber);

            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}

// The device side of IHelpActions: the phone's own dialer and SMS composer.
public sealed class DeviceHelpActions : IHelpActions
{
    public Task<bool> CallAsync(string phoneNumber) => Task.FromResult(Dialer.TryCall(phoneNumber));

    public async Task<bool> ComposeTextAsync(string phoneNumber, string body)
    {
        try
        {
            if (!Sms.Default.IsComposeSupported)
            {
                return false;
            }

            await Sms.Default.ComposeAsync(new SmsMessage(body, phoneNumber));

            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
