namespace WardlineAI.Maui.Services;

// Copy for the first-launch screens (startup and mode selection). The two mode
// names themselves live in ModeLabels and are not repeated here.
public static class WelcomeLabels
{
    public const string Welcome = "Добре дошли в WardlineAI";
    public const string Tagline = "Спокойно място за разговор и подкрепа.";
    public const string Anonymity = "Не са нужни име, телефон или имейл.";
    public const string ChooseHeading = "Как да започнем?";

    // --- the first screen's three choices ------------------------------------
    // Carrying on anonymously is the plain way in and stays the default; the
    // other two are offered, never required.
    public const string ChooseHowHeading = "Как искаш да продължиш?";

    public const string CreateAccount = "Създай акаунт";

    public const string CreateAccountDescription =
        "Избираш потребителско име и парола, за да влизаш в същия акаунт и от друго устройство.";

    public const string LoginDescription = "Вече имаш акаунт с потребителско име и парола.";

    public const string ContinueAnonymously = "Продължи анонимно";

    public const string ContinueAnonymouslyDescription =
        "Без потребителско име и без парола. Можеш да запазиш акаунт и по-късно от Настройки.";

    // The way on from the claim form when it was opened as a step on the way in.
    public const string ContinueIntoTheApp = "Продължи";

    public const string ProblemDescription = "Разговор и подкрепа, когато нещо те тревожи.";
    public const string ParentDescription = "Съвети и подкрепа за Вас като родител.";

    public const string ChoiceSavedButNotOpened = "Изборът е запазен, но екранът не можа да се отвори. Опитай отново.";
    public const string ChoiceNotSaved = "Не успяхме да запазим избора. Опитай отново.";

    public const string StartingSession = "Подготвяме анонимна сесия…";
    public const string FirstScreenNotOpened = "Първият екран не можа да се отвори. Затвори приложението и го отвори пак.";
    public const string ConnectionFailed = "Не успяхме да се свържем. Провери връзката си и опитай пак.";
    public const string Retry = "Опитай отново";
}
