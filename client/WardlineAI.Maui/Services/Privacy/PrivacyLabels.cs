namespace WardlineAI.Maui.Services.Privacy;

public static class PrivacyLabels
{
    public const string Title = "Поверителност и данни";

    public const string CollectedHeading = "Какво пазим";

    public const string AccountExplanation =
        "Акаунтът ти е анонимен номер, създаден на телефона ти. Няма име, "
        + "имейл, телефон или парола — и няма къде да ги въведеш дори да поискаш.";

    public const string ContentExplanation =
        "Пазим това, което сам(а) въведеш: записите в дневника, отговорите "
        + "на въпросника, съобщенията в чата и напредъка по плана ти. Те са "
        + "свързани само с анонимния ти номер.";

    public const string TrustedContactExplanation =
        "Ако добавиш доверен контакт, името, телефонът и имейлът му се "
        + "пазят криптирани — нечетими в базата данни дори за нас — и се "
        + "разчитат само за да ти ги покажем или за да изпратим SOS известие.";

    public const string NotCollectedHeading = "Какво не пазим";

    public const string NoDeviceTracking =
        "Не четем и не пазим идентификатор на устройството ти, нито го "
        + "използваме за проследяване.";

    public const string NoAnalytics =
        "Приложението няма вградени аналитични или проследяващи инструменти.";

    public const string NoIpRetention =
        "IP адресът ти не се записва в никакъв дневник и не се пази — "
        + "използва се за миг само за да спрем автоматизирани claims, "
        + "докато все още нямаш сесиен код.";

    public const string AiServiceExplanation =
        "Съобщенията и данните, изпратени за анализ, стигат до отделна "
        + "система само със съдържанието им — без анонимния ти номер и без "
        + "никакъв друг идентификатор, който би могъл да ги свърже с теб.";

    public const string DeleteHeading = "Изтриване на акаунта";

    public const string DeleteExplanation =
        "Изтриването спира достъпа до акаунта ти незабавно — сесията ти "
        + "спира да работи на момента. Записите остават в базата данни, "
        + "но вече не са достъпни през приложението.";

    public const string DeleteButton = "Изтрий акаунта си";

    public const string DeleteConfirmTitle = "Наистина ли да изтрием акаунта?";

    public const string DeleteConfirmMessage =
        "Това не може да бъде отменено. Ще загубиш достъп до дневника, "
        + "плана и разговорите си.";

    public const string DeleteConfirmAccept = "Изтрий";

    public const string DeleteConfirmCancel = "Отказ";

    public const string DeleteFailed = "Акаунтът не можа да бъде изтрит. Опитай отново.";

    public const string Retry = "Опитай отново";
}
