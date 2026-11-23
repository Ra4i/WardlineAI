namespace WardlineAI.Maui.Services.Privacy;

public static class PrivacyLabels
{
    public const string Title = "Поверителност и данни";

    public const string CollectedHeading = "Какво пазим";

    public const string AccountExplanation =
        "Акаунтът ти е анонимен номер, създаден на телефона ти. Няма име, "
        + "имейл или телефон — и няма къде да ги въведеш дори да поискаш.";

    // Added when optional accounts were: the paragraph above used to say there
    // was nowhere to enter a password either, and that stopped being true.
    public const string OptionalAccountExplanation =
        "По избор можеш да запазиш акаунта си с потребителско име и парола, "
        + "за да влизаш в същия акаунт и от друго устройство. Това е "
        + "доброволно — без него приложението работи точно както досега. "
        + "Потребителското име може да е измислено; имейл и телефон пак не "
        + "се искат. Паролата се пази само като необратим хеш.";

    public const string NoPasswordResetExplanation =
        "Няма възстановяване на парола. Точно защото не събираме имейл или "
        + "телефон, няма как да докажем, че един акаунт е твой. Ако забравиш "
        + "паролата, губиш достъпа до този акаунт — данните не се изтриват, "
        + "но никой, включително ние, не може да стигне до тях отново.";

    public const string ContentExplanation =
        "Пазим това, което сам(а) въведеш: записите в дневника, отговорите "
        + "на въпросника, съобщенията в чата и напредъка по плана ти. Те са "
        + "свързани само с анонимния ти номер.";

    public const string TrustedContactExplanation =
        "Ако добавиш доверен контакт, името и телефонът му се пазят "
        + "криптирани — нечетими в базата данни дори за нас — и се показват "
        + "само на теб. WardlineAI не изпраща нищо на контактите ти: ти "
        + "решаваш кога да им се обадиш или да им пишеш. Местоположението ти "
        + "попада само в текста, който сам(а) изпращаш.";

    public const string NotCollectedHeading = "Какво не пазим";

    public const string NoDeviceTracking =
        "Не четем и не пазим идентификатор на устройството ти, нито го "
        + "използваме за проследяване.";

    public const string NoAnalytics =
        "Приложението няма вградени аналитични или проследяващи инструменти.";

    public const string NoIpRetention =
        "IP адресът ти не се записва в никакъв дневник и не се пази — "
        + "използва се за миг само за да спрем автоматизирани заявки "
        + "(създаване на сесия и опити за вход).";

    // Honest about the one thing the brute-force defence has to remember.
    public const string LoginAttemptsExplanation =
        "Ако използваш вход с парола, броят на неуспешните опити се пази за "
        + "кратко в паметта на сървъра, свързан с потребителското име — за да "
        + "спрем автоматично разгадаване на пароли. Не се записва в база данни "
        + "и изчезва при рестарт.";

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
