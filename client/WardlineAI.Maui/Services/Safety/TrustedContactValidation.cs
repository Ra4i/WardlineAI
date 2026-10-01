namespace WardlineAI.Maui.Services.Safety;

// Checks the trusted-contact form before it is saved. Only what is plainly
// required or plainly malformed is rejected; the backend keeps the final say.
public static class TrustedContactValidation
{
    public static string? NameError(string? name) =>
        string.IsNullOrWhiteSpace(name) ? SafetyLabels.NameRequired : null;

    public static string? PhoneError(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            return SafetyLabels.PhoneRequired;
        }

        var text = phone.Trim();

        var allowed = text.All(c => char.IsDigit(c) || c is '+' or ' ' or '-' or '(' or ')');

        return allowed && text.Any(char.IsDigit) ? null : SafetyLabels.PhoneInvalid;
    }

    public static string? EmailError(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        var text = email.Trim();
        var at = text.IndexOf('@');

        return at > 0 && at < text.Length - 1 && !text.Contains(' ') ? null : SafetyLabels.EmailInvalid;
    }
}
