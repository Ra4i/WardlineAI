namespace WardlineAI.Maui.Services.Diary;

// The diary screen's wording, in Bulgarian like the rest of the UI. Same
// arrangement as SettingsLabels and ScreenLabels: one source, bound from the
// page, asserted by a test.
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

    // Nothing has been answered yet. Shown instead of a number so an untouched
    // scale never looks like an answer someone gave.
    public const string Unanswered = "—";

    public const string Saved = "Записано.";

    // The offline promise, said plainly. The entry is on the phone and will go
    // when there is signal — the one thing someone needs to know before they
    // put it in their pocket.
    public const string QueuedOffline = "Записано на телефона. Ще се изпрати, щом има връзка.";

    public const string NeedsAttention = "Записът не беше приет. Провери стойностите и опитай пак.";

    public const string DraftRecovered = "Възстановен незавършен запис.";

    public const string History = "Предишни записи";
    public const string NoEntriesYet = "Още няма записи.";
    public const string HistoryFailed = "Записите не можаха да се заредят.";
    public const string LoadMore = "Покажи още";
    public const string Retry = "Опитай отново";

    public const string UsedYes = "Употреби";
    public const string UsedNo = "Без употреба";

    // The scale ends, so a number has a meaning attached to it rather than
    // being a bare digit someone has to interpret.
    public const string MoodLow = "Тежък ден";
    public const string MoodHigh = "Добър ден";
    public const string CravingLow = "Никакво";
    public const string CravingHigh = "Много силно";

    // Preset tags. A starting vocabulary, not a closed list — the field next to
    // them takes anything, and TASK-015 counts repeats whichever way they were
    // entered. Presets exist because a blank box at the end of a hard day is
    // the point most people stop.
    public static IReadOnlyList<string> TriggerPresets { get; } =
        ["стрес", "самота", "скука", "компания", "конфликт", "умора", "пари", "тъга"];

    public static IReadOnlyList<string> HelpedPresets { get; } =
        ["разходка", "разговор", "спорт", "музика", "сън", "близък човек", "зает с нещо"];
}
