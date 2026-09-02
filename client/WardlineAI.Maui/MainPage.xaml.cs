using WardlineAI.Maui.Services;

namespace WardlineAI.Maui;

public partial class MainPage : ContentPage
{
    private readonly SessionService _session;
    private readonly WardlineApiClient _api;

    public MainPage(SessionService session, WardlineApiClient api)
    {
        InitializeComponent();

        _session = session;
        _api = api;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        try
        {
            var stored = await _session.InitializeAsync();

            // Round-trips through the authenticated pipeline, so a successful
            // call also proves the bearer header is being attached.
            var userId = await _api.GetUserIdAsync();

            StatusLabel.Text = userId == stored.UserId
                ? "Anonymous session active."
                : "Session mismatch — the stored token was replaced.";
            UserIdLabel.Text = userId;
        }
        catch (Exception exception)
        {
            // The message never contains the token: nothing here logs or
            // displays it.
            StatusLabel.Text = "Could not reach the API.";
            UserIdLabel.Text = exception.Message;
        }
    }
}
