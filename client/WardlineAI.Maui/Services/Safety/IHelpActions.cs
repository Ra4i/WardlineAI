namespace WardlineAI.Maui.Services.Safety;

// What the phone itself is asked to do from the "Help now" screen. Both calls
// only open the phone's own app (dialer, SMS composer) with the number, and the
// person still presses call or send. They answer false when the device cannot do
// it (a tablet, an emulator without a phone app), so the screen can say so.
public interface IHelpActions
{
    Task<bool> CallAsync(string phoneNumber);

    Task<bool> ComposeTextAsync(string phoneNumber, string body);
}
