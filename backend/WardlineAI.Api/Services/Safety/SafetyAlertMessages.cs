using System.Globalization;

namespace WardlineAI.Api.Services.Safety;

public sealed record AlertMessage(string Subject, string Body);

// The last position the app reported while Safe Mode was on, and when.
public sealed record AlertLocation(double Latitude, double Longitude, DateTimeOffset RecordedAt);

// The words a trusted contact receives. The SOS button and the Safe Mode
// inactivity check say different things and must not be confused: the first is
// something the person pressed, the second is only silence.
public static class SafetyAlertMessages
{
    public static AlertMessage Sos(AlertLocation? location)
    {
        var body =
            "This is an automated alert from WardlineAI: someone who lists you as a "
            + "trusted contact has triggered their SOS button. Please check on them.";

        if (location is not null)
        {
            body += $"\n\nLast known location (recorded {Time(location)} UTC): {MapLink(location)}";
        }

        return new AlertMessage("WardlineAI SOS alert", body);
    }

    public static AlertMessage Inactivity(string? contactName, int minutes, AlertLocation? location)
    {
        var greeting = string.IsNullOrWhiteSpace(contactName) ? "Здравейте," : $"Здравейте, {contactName.Trim()},";

        var body =
            $"{greeting}\n\n"
            + "Това е автоматично съобщение от WardlineAI. Човек, който ви е посочил като доверен "
            + $"контакт в WardlineAI, не е показвал активност от {minutes} минути. "
            + "Моля, свържете се с него и проверете дали е добре.";

        if (location is not null)
        {
            body +=
                $"\n\nПоследно известно местоположение (не е непременно текущото): {MapLink(location)}"
                + $"\nЗаписано на {Time(location)} UTC.";
        }

        return new AlertMessage("WardlineAI: липса на активност", body);
    }

    private static string MapLink(AlertLocation location)
    {
        var lat = location.Latitude.ToString("F6", CultureInfo.InvariantCulture);
        var lon = location.Longitude.ToString("F6", CultureInfo.InvariantCulture);

        return $"https://www.openstreetmap.org/?mlat={lat}&mlon={lon}#map=16/{lat}/{lon}";
    }

    private static string Time(AlertLocation location) =>
        location.RecordedAt.UtcDateTime.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
}
