using System.Globalization;

namespace WardlineAI.Maui.Services.Safety;

// The text the person sends to a trusted contact from their own SMS app.
// Nothing here is sent by WardlineAI: the app only prefills the composer.
public static class HelpNowMessage
{
    public const string Request = "Имам нужда от помощ. Моля, обади ми се.";

    public const string WhereIAm = "Ето къде съм:";

    // An OpenStreetMap link to the one position taken when the button was tapped.
    // Invariant culture: a decimal comma would break the link on a Bulgarian phone.
    public static string OpenStreetMapLink(GeoPosition position)
    {
        var latitude = position.Latitude.ToString("0.00000", CultureInfo.InvariantCulture);
        var longitude = position.Longitude.ToString("0.00000", CultureInfo.InvariantCulture);

        return $"https://www.openstreetmap.org/?mlat={latitude}&mlon={longitude}#map=17/{latitude}/{longitude}";
    }

    public static string Build(GeoPosition? position) =>
        position is { } where ? $"{Request} {WhereIAm} {OpenStreetMapLink(where)}" : Request;

    // Digits and a leading plus only: spaces, dashes and brackets are for people,
    // and a dialer or SMS composer is safer without them.
    public static string DialableNumber(string phoneNumber)
    {
        var trimmed = phoneNumber.Trim();
        var digits = new string([.. trimmed.Where(char.IsAsciiDigit)]);

        return trimmed.StartsWith('+') ? "+" + digits : digits;
    }
}
