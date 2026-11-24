namespace WardlineAI.Maui.Services.PeerChat;

public static class PeerChatLabels
{
    public const string Title = "Чат за взаимопомощ";

    // The dashboard card's line under the title.
    public const string CardLine = "Само за родители в приложението. Не е личен чат.";

    // The note that stays on the chat screen, whatever else changes.
    public const string PersistentNote =
        "Съобщенията се виждат от другите родители в приложението и не са лични. "
        + "Не споделяй лични данни.";

    public const string DangerLine = "При опасност звънни на 112.";

    public const string HelpNowLink = "Помощ сега";

    // The one-time notice. Short enough to read at a glance, and it still says
    // everything that is true: who can read it, that it is not private, what
    // not to write, that names are pseudonyms and parents are not verified, how
    // long messages stay, that they can be reported, and that nobody watches
    // it and it is not a crisis line.
    public const string NoticeTitle = "Преди да влезеш в чата";

    public const string NoticeReaders =
        "Съобщенията се виждат от другите родители в приложението и не са лични.";

    public const string NoticeNoPersonalData =
        "Не пиши лични данни: имена, телефони, адреси, имейли, връзки.";

    public const string NoticePseudonym =
        "Пишеш с псевдоним (напр. „Родител K7M4“). Не проверяваме дали някой е "
        + "родител — режимът се избира сам.";

    public const string NoticeRetentionAndReport =
        "Съобщенията се изтриват след {0} дни. Можеш да докладваш съобщение, което не е наред.";

    public const string NoticeNotMonitored =
        "Чатът не е кризисна линия и не се следи в реално време. " + DangerLine;

    public const string NoticeAccept = "Разбирам";

    public const string NoticeRetentionFallback =
        "Съобщенията се изтриват след няколко дни. Можеш да докладваш съобщение, което не е наред.";

    public static string NoticeRetentionFor(int days) =>
        days > 0 ? string.Format(NoticeRetentionAndReport, days) : NoticeRetentionFallback;

    public static IReadOnlyList<string> NoticeLines(int retentionDays) =>
    [
        NoticeReaders,
        NoticeNoPersonalData,
        NoticePseudonym,
        NoticeRetentionFor(retentionDays),
        NoticeNotMonitored,
    ];

    public const string InputPlaceholder = "Напиши съобщение…";
    public const string Send = "Изпрати";
    public const string Mine = "Ти";
    public const string Report = "Докладвай";
    public const string Reported = "Докладвано. Благодарим ти.";
    public const string Loading = "Зареждаме чата…";
    public const string Empty = "Още няма съобщения. Можеш да започнеш разговора.";
    public const string Retry = "Опитай отново";

    public const string ReportTitle = "Да докладваме ли съобщението?";
    public const string ReportBody = "Ще бъде проверено, а ако го докладват няколко души, ще се скрие.";
    public const string ReportAccept = "Докладвай";
    public const string ReportCancel = "Отказ";

    // What the server's refusals turn into. The wording for a refused message
    // itself comes from the server, which says exactly what was wrong with it.
    public const string NotAParent =
        "Този чат е само за родители. Смени режима си от настройките, за да влезеш.";

    public const string Unavailable = "Чатът за взаимопомощ в момента не е наличен.";

    public const string TooFast = "Изпращаш твърде бързо. Изчакай малко и опитай отново.";

    public const string NoConnection = "Няма връзка със сървъра. Опитай отново след малко.";

    public const string SendFailed = "Съобщението не можа да се изпрати. Опитай отново.";

    public const string ReportFailed = "Докладът не можа да се изпрати. Опитай отново.";

    public const string TooLong = "Съобщението е твърде дълго. Най-много {0} знака.";

    public const string EmptyMessage = "Напиши съобщение, преди да го изпратиш.";

    public const int MaxMessageLength = 500;
}
