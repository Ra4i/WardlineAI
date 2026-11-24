namespace WardlineAI.Maui.Services.Safety;

public static class SafetyLabels
{
    public const string ContactsTitle = "Доверени контакти";
    public const string AddContact = "Добави контакт";
    public const string ManageContacts = "Управлявай контактите";
    public const string EditContact = "Редактирай";
    public const string DeleteContact = "Изтрий";
    public const string NoContacts = "Все още нямаш добавени доверени контакти.";
    public const string LoadFailed = "Контактите не можаха да се заредят.";
    public const string SaveFailed = "Контактът не можа да се запази.";
    public const string DeleteFailed = "Контактът не можа да се изтрие.";
    public const string Retry = "Опитай отново";

    public const string NamePrompt = "Име";
    public const string PhonePrompt = "Телефонен номер";
    public const string RelationshipPrompt = "Връзка (по избор, напр. „родител“)";
    public const string Cancel = "Отказ";
    public const string Save = "Запази";

    public const string NameRequired = "Напиши име.";
    public const string PhoneRequired = "Напиши телефонен номер.";
    public const string PhoneInvalid = "Номерът не изглежда правилно. Използвай цифри, интервали и знака +.";
    public const string NoContactsHint =
        "Добави човек, на когото се доверяваш. От екрана „Помощ сега“ ще можеш да му се обадиш или да му пишеш.";
    public const string DeleteTitle = "Да изтрием ли контакта?";
    public const string DeleteBody = "{0} ще бъде премахнат от списъка ти.";

    // The consent text. It says three things and nothing more.
    public const string ConsentTitle = "Преди да добавиш доверен контакт";
    public const string ConsentSendsNothingHeading = "Нищо не се изпраща";
    public const string ConsentSendsNothingItem = "WardlineAI не изпраща нищо на контактите ти.";
    public const string ConsentYouChooseHeading = "Ти решаваш";
    public const string ConsentYouChooseItem = "Ти избираш кога да им се обадиш или да им пишеш.";
    public const string ConsentLocationHeading = "Местоположение";
    public const string ConsentLocationItem =
        "Местоположението ти попада само в текста, който сам(а) изпращаш.";
    public const string ConsentBody =
        ConsentSendsNothingItem + " " + ConsentYouChooseItem + " " + ConsentLocationItem;
    public const string ConsentAccept = "Разбирам, продължи";
    public const string ConsentDecline = "Назад";

    // "Help now": the one screen behind the SOS button and the dashboard card.
    public const string HelpNowTitle = "Помощ сега";
    public const string HelpNowIntro =
        "Обади се или пиши на човек, на когото се доверяваш. WardlineAI не изпраща нищо на контактите ти: ти решаваш кога да им се обадиш или да им пишеш.";
    public const string HelpNowContactsHeading = "Твоите доверени контакти";
    public const string HelpNowNoContacts = "Нямаш доверени контакти. Можеш да добавиш такъв.";
    public const string HelpNowContactsFailed = "Контактите не можаха да се заредят.";
    public const string HelpNowHelplinesHeading = "Телефони за помощ";
    public const string HelpNowHelplinesIntro = "Обади се на едно от следните, или на спешния номер за твоята страна.";
    public const string CallContact = "Обади се";
    public const string TextContact = "Изпрати текст";
    public const string FindingLocation = "Взимаме местоположението ти за текста…";
    public const string TextWithoutLocation =
        "Текстът е без местоположение, защото нямаме достъп до него. Можеш да го разрешиш от настройките на телефона.";
    public const string TextUnavailable = "Този телефон не може да изпраща текстови съобщения.";
    public const string CallUnavailable = "Този телефон не може да се обажда.";
}
