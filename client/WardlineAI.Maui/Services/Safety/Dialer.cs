namespace WardlineAI.Maui.Services.Safety;

// Opens the phone app with the number filled in; the person still presses call.
// A device that cannot dial (a tablet, an emulator without a phone app) does nothing.
public static class Dialer
{
    public static async Task CallAsync(string phoneNumber)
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
