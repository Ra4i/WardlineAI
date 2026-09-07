namespace WardlineAI.Maui.Services.Chat;

// The chat screen's wording, in Bulgarian like the rest of the UI. Same
// arrangement as DiaryLabels and ProgressLabels: one source, asserted by a
// test where the wording is logic rather than layout.
public static class ChatLabels
{
    // Tab title and the small persona badge above the messages — the
    // screen's own visible sign that it is a different persona, on top of
    // what the AI service actually says. Matches the wording DashboardPresenter
    // already links to this screen with, so a parent sees the same name in
    // both places.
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

    public const string EmptyHistory = "Все още няма съобщения. Напиши нещо, когато си готов(а).";
    public const string HistoryFailed = "Разговорът не можа да се зареди.";
    public const string Retry = "Опитай отново";

    // Shown in place of the reply that never arrived — the calm, clear
    // message TASK-018 requires instead of a silent hang or a raw error.
    public const string ReplyFailed =
        "Съобщението не можа да се получи. Провери връзката си, или потърси помощ отдолу.";

    // The crisis-resources link, visible on the chat screen itself rather
    // than relying only on the floating SOS button every screen already
    // carries — this is exactly where someone in acute distress may be
    // typing, and it should not take a second thought to find.
    public const string CrisisPrompt = "Имаш нужда от спешна помощ?";
    public const string CrisisAction = "Виж кризисни ресурси";
}
