namespace WardlineAI.Maui.Services.Safety;

// TrustedContactsPage, TrustedContactConsentPage and SafeModePage's wording,
// in Bulgarian like the rest of the UI — same arrangement as SettingsLabels,
// for the same reason: one source a test can read without a device.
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

    // The consent screen. Plain language, stating exactly what adding a
    // contact enables and nothing more — see TASK-022.
    public const string ConsentTitle = "Преди да добавиш доверен контакт";
    public const string ConsentBody =
        "Доверен контакт ще бъде уведомен, ако използваш SOS. "
        + "Ако включиш Безопасен режим, той ще може да вижда местоположението "
        + "ти само докато режимът е включен — никога след това.";
    public const string ConsentAccept = "Разбирам, продължи";
    public const string ConsentDecline = "Назад";

    public const string SafeModeTitle = "Безопасен режим";
    public const string SafeModeOn = "Безопасен режим е включен";
    public const string SafeModeOff = "Безопасен режим е изключен";
    public const string SafeModeExplanation =
        "Докато е включен, избраните от теб доверени контакти могат да виждат "
        + "местоположението ти. Изключваш го по всяко време.";
    public const string SafeModeNeedsContact =
        "Добави поне един доверен контакт, за да включиш Безопасен режим.";
    public const string SafeModePermissionDenied =
        "Безопасен режим се нуждае от достъп до местоположението, за да работи. "
        + "Разреши достъп от настройките на телефона и опитай пак.";
    public const string SafeModeThreshold = "Известие при липса на активност (минути)";
    public const string SafeModeLoadFailed = "Състоянието не можа да се зареди.";
    public const string SafeModeActionFailed = "Действието не можа да се завърши.";
}
