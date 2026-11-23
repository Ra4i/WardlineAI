namespace WardlineAI.Maui.Services.Safety;

public static class SafetyLabels
{
    public const string ContactsTitle = "Доверени контакти";
    public const string AddContact = "Добави контакт";
    public const string EditContact = "Редактирай";
    public const string DeleteContact = "Изтрий";
    public const string NoContacts = "Все още нямаш добавени доверени контакти.";
    public const string LoadFailed = "Контактите не можаха да се заредят.";
    public const string SaveFailed = "Контактът не можа да се запази.";
    public const string DeleteFailed = "Контактът не можа да се изтрие.";
    public const string Retry = "Опитай отново";

    public const string NamePrompt = "Име";
    public const string PhonePrompt = "Телефонен номер";
    public const string EmailPrompt = "Имейл (по избор)";
    public const string RelationshipPrompt = "Връзка (по избор, напр. „родител“)";
    public const string Cancel = "Отказ";
    public const string Save = "Запази";

    public const string NameRequired = "Напиши име.";
    public const string PhoneRequired = "Напиши телефонен номер.";
    public const string PhoneInvalid = "Номерът не изглежда правилно. Използвай цифри, интервали и знака +.";
    public const string EmailInvalid = "Имейлът не изглежда правилно.";
    public const string NoContactsHint = "Добави човек, на когото се доверяваш. Той ще бъде уведомен, ако използваш SOS.";
    public const string DeleteTitle = "Да изтрием ли контакта?";
    public const string DeleteBody = "{0} вече няма да бъде уведомяван, ако използваш SOS.";
    public const string SosContactPending = "Доверен контакт ще бъде уведомен.";
    public const string SosContactNotified = "Довереният контакт е уведомен.";

    public const string ConsentTitle = "Преди да добавиш доверен контакт";
    public const string ConsentBody = ConsentSosItem + " " + ConsentLocationItem;
    public const string ConsentSosHeading = "Известие при SOS";
    public const string ConsentSosItem = "Доверен контакт ще бъде уведомен, ако използваш SOS.";
    public const string ConsentLocationHeading = "Местоположение";
    public const string ConsentLocationItem =
        "Ако включиш Безопасен режим и не покажеш активност в приложението през "
        + "избраното от теб време, посочените от теб контакти ще бъдат уведомени и "
        + "ще получат последното известно ти местоположение. Местоположението не се "
        + "следи на живо и се изтрива, когато изключиш Безопасен режим.";
    public const string ConsentAccept = "Разбирам, продължи";
    public const string ConsentDecline = "Назад";

    public const string SafeModeTitle = "Безопасен режим";
    public const string SafeModeOn = "Безопасен режим е включен";
    public const string SafeModeOff = "Безопасен режим е изключен";
    public const string SafeModeExplanation =
        "Ако не покажеш активност за избраното време, доверените ти контакти ще бъдат "
        + "уведомени и ще получат последното известно ти местоположение. "
        + "Местоположението не се следи на живо.";
    public const string SafeModeLocationOnlyWhileOpen =
        "Местоположението се изпраща само докато приложението е отворено. Ако не го "
        + "отваряш, няма да се обновява, а контактите ще бъдат уведомени след избраното време. "
        + "Когато изключиш Безопасен режим, запазеното местоположение се изтрива.";
    public const string SafeModeThresholdMinimum = "Минимум: {0} минути";
    public const string SafeModeNeedsContact =
        "Добави поне един доверен контакт, за да включиш Безопасен режим.";
    public const string SafeModeContactsRemoved =
        "Безопасен режим беше изключен, защото изтри последния си доверен контакт, "
        + "а няма кого да известим. Запазеното местоположение също е изтрито. "
        + "Добави контакт и включи режима отново.";
    public const string SafeModePermissionDenied =
        "Безопасен режим се нуждае от достъп до местоположението, за да работи. "
        + "Разреши достъп от настройките на телефона и опитай пак.";
    public const string SafeModeThreshold = "Известие при липса на активност (минути)";
    public const string SafeModeLoadFailed = "Състоянието не можа да се зареди.";
    public const string SafeModeActionFailed = "Действието не можа да се завърши.";
}
