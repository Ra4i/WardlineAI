namespace WardlineAI.Maui.Services.Diary;

public static class DiaryLabels
{
    public const string Question = "Как мина днес?";

    public const string Mood = "Настроение";
    public const string Craving = "Желание за употреба";
    public const string UsedToday = "Употреби ли днес?";
    public const string Yes = "Да";
    public const string No = "Не";

    public const string Triggers = "Какво го предизвика?";
    public const string WhatHelped = "Какво помогна?";
    public const string Note = "Нещо друго?";

    public const string AddTag = "Добави";
    public const string TagPlaceholder = "Добави своя дума";
    public const string NotePlaceholder = "По желание";

    public const string Save = "Запази";
    public const string Saving = "Запазва се…";
    public const string Update = "Обнови";

    public const string Unanswered = "—";

    public const string Saved = "Записано.";

    public const string QueuedOffline = "Записано на телефона. Ще се изпрати, щом има връзка.";

    public const string NeedsAttention = "Записът не беше приет. Провери стойностите и опитай пак.";

    public const string DraftRecovered = "Възстановен незавършен запис.";

    public const string Insights = "Какво се забелязва";

    public const string NoPatternYet = "Засега няма ясна повторяемост. И това е информация.";

    public const string NotEnoughData = "Още няма достатъчно записи. Продължавай — с времето ще има какво да покажем.";

    public const string NotEnoughDataWithCount = "Още {0} записа и ще има какво да покажем.";

    public const string InsightsFailed = "Наблюденията не можаха да се заредят.";

    public const string History = "Предишни записи";
    public const string NoEntriesYet = "Още няма записи.";
    public const string HistoryFailed = "Записите не можаха да се заредят.";
    public const string LoadMore = "Покажи още";
    public const string Retry = "Опитай отново";

    public const string UsedYes = "Употреби";
    public const string UsedNo = "Без употреба";

    public const string MoodLow = "Тежък ден";
    public const string MoodHigh = "Добър ден";
    public const string CravingLow = "Никакво";
    public const string CravingHigh = "Много силно";

    public const string ScaleOption = "{0}: {1} от {2}";
    public const string Selected = "избрано";

    public static IReadOnlyList<string> TriggerPresets { get; } =
        ["стрес", "самота", "скука", "компания", "конфликт", "умора", "пари", "тъга"];

    public static IReadOnlyList<string> HelpedPresets { get; } =
        ["разходка", "разговор", "спорт", "музика", "сън", "близък човек", "зает с нещо"];
}
