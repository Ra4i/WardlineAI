namespace WardlineAI.Api.Services.Accounts;

// Length and nothing else. No composition rules, and nothing is trimmed: a
// password that begins or ends with a space was chosen that way, and silently
// changing it would mean the password that worked once stops working.
public static class PasswordPolicy
{
    public static bool IsAcceptable(string? password, int minLength, int maxLength, out string? problem)
    {
        if (string.IsNullOrEmpty(password))
        {
            problem = "Паролата е задължителна.";
            return false;
        }

        if (password.Length < minLength)
        {
            problem = $"Паролата трябва да е поне {minLength} знака.";
            return false;
        }

        if (password.Length > maxLength)
        {
            problem = $"Паролата трябва да е най-много {maxLength} знака.";
            return false;
        }

        problem = null;
        return true;
    }
}
