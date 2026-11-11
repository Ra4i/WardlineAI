namespace WardlineAI.Maui.Services.Account;

// Copy for the two optional account screens. Nothing here is on the path of a
// user who stays anonymous.
public static class AccountLabels
{
    // --- "Запази акаунта" (claim), reached from Settings ----------------------
    public const string SaveTitle = "Запази акаунта";

    public const string SaveHeading = "Запази този акаунт";

    public const string SaveExplanation =
        "По подразбиране приложението работи анонимно и всичко остава само на това устройство. "
        + "Ако искаш да влизаш в същия акаунт и от друго устройство, избери потребителско име и парола.";

    public const string SaveStillAnonymous =
        "Не са нужни име, телефон или имейл. Потребителското име може да е измислено.";

    // The whole point of the screen, said before the fields rather than after.
    public const string NoPasswordReset =
        "ВАЖНО: няма възстановяване на парола. Приложението не събира имейл, затова няма как да "
        + "докажем, че акаунтът е твой. Ако забравиш паролата, губиш достъпа до този акаунт.";

    public const string Username = "Потребителско име";
    public const string Password = "Парола";
    public const string PasswordAgain = "Повтори паролата";

    public const string UsernameHint = "Букви, цифри и . _ -";
    public const string PasswordHint = "Поне 8 знака";

    public const string Save = "Запази акаунта";

    public const string Saved = "Акаунтът е запазен. Запиши си паролата на сигурно място.";

    // --- "Вход" (login), reached from the first screen ------------------------
    public const string LoginTitle = "Вход";

    public const string LoginHeading = "Вход в запазен акаунт";

    public const string LoginExplanation =
        "Ако вече си запазил акаунт с потребителско име и парола, влез тук. "
        + "Ако не си, просто продължи — приложението работи и без акаунт.";

    public const string Login = "Влез";

    public const string ContinueAnonymously = "Продължи без акаунт";

    // --- failures -------------------------------------------------------------
    // One message for every way a login can fail, exactly as the API answers:
    // wrong name, wrong password and a temporarily locked account are the same
    // thing as far as this screen is concerned.
    public const string LoginFailed =
        "Грешно потребителско име или парола. Ако си опитвал няколко пъти, изчакай малко и опитай отново.";

    public const string UsernameTaken = "Това потребителско име е заето. Опитай друго.";

    public const string AlreadyHasAccount =
        "Този профил вече има потребителско име и парола. Няма как да бъдат сменени.";

    public const string TooManyAttempts = "Твърде много опити. Изчакай малко и опитай отново.";

    public const string ConnectionFailed = "Не успяхме да се свържем. Провери връзката си и опитай пак.";

    public const string PasswordsDoNotMatch = "Двете пароли не съвпадат.";

    public const string UsernameRequired = "Потребителското име е задължително.";

    public const string UsernameLength = "Потребителското име трябва да е между 3 и 32 знака.";

    public const string UsernameCharacters =
        "Потребителското име може да съдържа само букви, цифри и знаците . _ -";

    public const string UsernameNeedsLetterOrDigit =
        "Потребителското име трябва да съдържа поне една буква или цифра.";

    public const string PasswordRequired = "Паролата е задължителна.";

    public const string PasswordTooShort = "Паролата трябва да е поне 8 знака.";

    public const string PasswordTooLong = "Паролата трябва да е най-много 128 знака.";

    // --- Settings, where the claim flow is offered ----------------------------
    public const string SettingsEntry = "Запази акаунта";

    public const string SettingsEntryAnonymous = "Сега използваш приложението анонимно.";

    public const string SettingsEntryClaimed = "Влязъл си като: ";

    // --- "Изход", in Settings and only for somebody who has an account -------
    // An anonymous user is never shown this: their token is the only key to
    // their data, so there is nothing to sign out of and signing out would
    // lose it.
    public const string SignOut = "Изход";

    public const string SignOutTitle = "Изход от акаунта";

    public const string SignOutExplanation =
        "Ще излезеш от акаунта на това устройство. Данните ти остават в акаунта — ще ги видиш пак, "
        + "щом влезеш със същото потребителско име и парола.";

    public const string SignOutCancel = "Отказ";
}
