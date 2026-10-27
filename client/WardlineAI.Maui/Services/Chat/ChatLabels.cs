namespace WardlineAI.Maui.Services.Chat;

public static class ChatLabels
{
    public const string PsychologistAvatarGlyph = "🩺";
    public const string PsychologistAvatarLabel = "Психолог";

    public const string ParentTitle = "Асистент за родители";
    public const string ParentAvatarGlyph = "👪";
    public const string ParentAvatarLabel = "Асистент за родители";

    public static string TitleFor(AppMode mode) => mode == AppMode.Parent ? ParentTitle : ScreenLabels.Chat;

    public static string AvatarGlyphFor(AppMode mode) =>
        mode == AppMode.Parent ? ParentAvatarGlyph : PsychologistAvatarGlyph;

    public static string AvatarLabelFor(AppMode mode) =>
        mode == AppMode.Parent ? ParentAvatarLabel : PsychologistAvatarLabel;

    public const string InputPlaceholder = "Напиши нещо…";
    public const string Send = "Изпрати";

    public const string EmptyHistory = "Все още няма съобщения. Напиши нещо, когато поискаш.";
    public const string HistoryFailed = "Разговорът не можа да се зареди.";
    public const string Retry = "Опитай отново";

    public const string ReplyFailed =
        "Съобщението не можа да се получи. Провери връзката си и опитай отново.";

    public const string NewConversation = "Нов разговор";
    public const string NewConversationTitle = "Нов разговор?";
    public const string NewConversationMessage =
        "Асистентът ще започне на чисто и няма да помни досегашния разговор.";
    public const string NewConversationAccept = "Започни";
    public const string NewConversationCancel = "Отказ";
    public const string NewConversationFailed = "Не успяхме да започнем нов разговор. Опитай отново.";

    public const string AutomatedReminder = "Автоматичен асистент, не човек и не специалист.";
    public const string Typing = "Асистентът пише…";
    public const string Loading = "Зареждаме разговора…";

    public const string CrisisPrompt = "Имаш нужда от спешна помощ?";
    public const string CrisisAction = "Виж кризисни ресурси";
}
