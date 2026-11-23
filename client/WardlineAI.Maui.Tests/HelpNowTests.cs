using System.Globalization;

namespace WardlineAI.Maui.Tests;

// "Help now" sends nothing and stores nothing: the app prefills the phone's own
// SMS composer, and the person presses send. These tests pin the text, the
// location rule (taken at tap time, never without permission) and what the
// screen is told when the location is missing.
public class HelpNowTests
{
    private static readonly TrustedContact Mother = new(
        "c1", "Мама", "+359 88 123-4567", "Родител", 0, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);

    private sealed class FakeHelpActions : IHelpActions
    {
        public bool Supported { get; set; } = true;

        public List<string> Calls { get; } = [];

        public List<(string Number, string Body)> Texts { get; } = [];

        public Task<bool> CallAsync(string phoneNumber)
        {
            Calls.Add(phoneNumber);

            return Task.FromResult(Supported);
        }

        public Task<bool> ComposeTextAsync(string phoneNumber, string body)
        {
            Texts.Add((phoneNumber, body));

            return Task.FromResult(Supported);
        }
    }

    [Fact]
    public void The_link_points_at_openstreetmap_with_a_dot_for_the_decimal_point_in_any_culture()
    {
        var previous = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("bg-BG");

            Assert.Equal(
                "https://www.openstreetmap.org/?mlat=42.69770&mlon=23.32170#map=17/42.69770/23.32170",
                HelpNowMessage.OpenStreetMapLink(new GeoPosition(42.6977, 23.3217)));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void The_link_keeps_the_sign_of_a_southern_or_western_position()
    {
        Assert.Equal(
            "https://www.openstreetmap.org/?mlat=-33.86880&mlon=-70.12345#map=17/-33.86880/-70.12345",
            HelpNowMessage.OpenStreetMapLink(new GeoPosition(-33.8688, -70.12345)));
    }

    [Fact]
    public void The_text_is_in_bulgarian_and_carries_the_link_when_there_is_a_position()
    {
        var text = HelpNowMessage.Build(new GeoPosition(42.0, 23.0));

        Assert.StartsWith("Имам нужда от помощ.", text, StringComparison.Ordinal);
        Assert.Contains("Ето къде съм: https://www.openstreetmap.org/?mlat=42.00000&mlon=23.00000", text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_text_has_no_link_and_no_placeholder_without_a_position()
    {
        var text = HelpNowMessage.Build(null);

        Assert.Equal(HelpNowMessage.Request, text);
        Assert.DoesNotContain("openstreetmap", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("+359 88 123-4567", "+359881234567")]
    [InlineData("(02) 000-000", "02000000")]
    [InlineData("  0888 123 456 ", "0888123456")]
    [InlineData("112", "112")]
    public void The_number_is_reduced_to_digits_and_a_leading_plus(string typed, string expected)
    {
        Assert.Equal(expected, HelpNowMessage.DialableNumber(typed));
    }

    [Fact]
    public async Task Texting_asks_for_the_location_once_at_tap_time_and_opens_the_composer_with_it()
    {
        var geolocation = new FakeGeolocationProvider { NextPosition = new GeoPosition(42.5, 23.5) };
        var actions = new FakeHelpActions();
        var service = new HelpNowService(geolocation, actions);

        Assert.Equal(0, geolocation.LocationRequests);

        var outcome = await service.TextAsync(Mother);

        Assert.Equal(HelpTextOutcome.Composed, outcome);
        Assert.Equal(1, geolocation.LocationRequests);

        var (number, body) = Assert.Single(actions.Texts);
        Assert.Equal("+359881234567", number);
        Assert.Contains("mlat=42.50000&mlon=23.50000", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_denied_permission_still_opens_the_composer_without_the_location_and_says_so()
    {
        var geolocation = new FakeGeolocationProvider { PermissionGranted = false };
        var actions = new FakeHelpActions();
        var service = new HelpNowService(geolocation, actions);

        var outcome = await service.TextAsync(Mother);

        Assert.Equal(HelpTextOutcome.ComposedWithoutLocation, outcome);
        Assert.Equal(0, geolocation.LocationRequests);

        var (_, body) = Assert.Single(actions.Texts);
        Assert.Equal(HelpNowMessage.Request, body);
        Assert.False(string.IsNullOrWhiteSpace(SafetyLabels.TextWithoutLocation));
    }

    [Fact]
    public async Task A_position_that_cannot_be_read_is_treated_like_a_denied_permission()
    {
        var geolocation = new FakeGeolocationProvider { NextPosition = null };
        var actions = new FakeHelpActions();

        var outcome = await new HelpNowService(geolocation, actions).TextAsync(Mother);

        Assert.Equal(HelpTextOutcome.ComposedWithoutLocation, outcome);
        Assert.Equal(HelpNowMessage.Request, Assert.Single(actions.Texts).Body);
    }

    [Fact]
    public async Task A_phone_with_no_sms_composer_is_reported_rather_than_ignored()
    {
        var actions = new FakeHelpActions { Supported = false };

        var outcome = await new HelpNowService(new FakeGeolocationProvider(), actions).TextAsync(Mother);

        Assert.Equal(HelpTextOutcome.Unavailable, outcome);
    }

    [Fact]
    public async Task Calling_opens_the_dialer_with_the_cleaned_number_and_reports_a_phone_that_cannot()
    {
        var actions = new FakeHelpActions();
        var service = new HelpNowService(new FakeGeolocationProvider(), actions);

        Assert.True(await service.CallAsync(Mother));
        Assert.Equal(["+359881234567"], actions.Calls);

        actions.Supported = false;
        Assert.False(await service.CallAsync(Mother));
    }

    [Fact]
    public async Task Calling_never_reads_the_location()
    {
        var geolocation = new FakeGeolocationProvider();

        await new HelpNowService(geolocation, new FakeHelpActions()).CallAsync(Mother);

        Assert.Equal(0, geolocation.LocationRequests);
    }
}
