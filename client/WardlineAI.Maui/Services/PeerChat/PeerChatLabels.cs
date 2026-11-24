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

    // The one-time notice. Says, in order: who can read it, that it is not
    // private, that names are pseudonyms, that parents are not verified, how long
    // messages stay, that they can be reported, and that nobody watches it.
    public const string NoticeTitle = "Преди да влезеш в чата";

    public const string NoticeReaders =
        "Това е общ чат за всички родители в приложението. Съобщенията ти се виждат от всички тях.";

    public const string NoticeNotPrivate =
        "Чатът не е личен. Не пиши имена, телефони, адреси, имейли или връзки.";

    public const string NoticePseudonym =
        "Пишеш с псевдоним (например „Родител K7M4“). Той е един и същ за теб, "
        + "но не издава коя си.";

    public const string NoticeNotVerified =
        "Не проверяваме дали някой наистина е родител — режимът се избира сам.";

    public const string NoticeRetention =
        "Съобщенията се изтриват автоматично след {0} дни.";

    public const string NoticeReport =
        "Можеш да докладваш съобщение, което не е наред. Ако няколко различни "
        + "души го докладват, то се скрива.";

    public const string NoticeNotMonitored =
        "Чатът не се следи в реално време и не е кризисна линия. " + DangerLine;

    public const string NoticeAccept = "Разбирам";

    public const string NoticeRetentionFallback = "Съобщенията се изтриват автоматично след няколко дни.";

    public static string NoticeRetentionFor(int days) =>
        days > 0 ? string.Format(NoticeRetention, days) : NoticeRetentionFallback;

    public static IReadOnlyList<string> NoticeLines(int retentionDays) =>
    [
        NoticeReaders,
        NoticeNotPrivate,
        NoticePseudonym,
        NoticeNotVerified,
        NoticeRetentionFor(retentionDays),
        NoticeReport,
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
