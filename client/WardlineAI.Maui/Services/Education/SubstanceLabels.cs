namespace WardlineAI.Maui.Services.Education;

public static class SubstanceLabels
{
    public const string SectionTitle = "Азбука на наркотиците";
    public const string SectionIntro = "Кратка информация за отделните вещества, обобщена по drugsinfo-bg.org.";
    public const string SearchPlaceholder = "Търси по име";
    public const string NoMatches = "Няма вещество с такова име.";

    public const string WhatItIs = "Какво е";
    public const string OtherNames = "Други имена";
    public const string Effects = "Ефекти";
    public const string LongTermEffects = "Дългосрочни ефекти";
    public const string Addiction = "Зависимост";
    public const string Risks = "Рискове";
    public const string DangerousCombinations = "Опасни комбинации";
    public const string EmergencySigns = "Спешни признаци";
    public const string WarningSigns = "Как да разпознаем употреба";
    public const string HowToHelp = "Как да помогнем";

    public const string EmergencyTitle = "При спешен случай звъни на 112";
    public const string EmergencyCall = "Обади се на 112";

    public const string Source = "Източник: drugsinfo-bg.org";
    public const string Disclaimer = "Информацията е обобщена и не замества консултация със специалист.";
    public const string Helpline = "Национална информационна линия: 0888 99 18 66 (делнични дни, 9–17 ч.)";
    public const string HelplineNumber = "0888991866";

    public static string CategoryLabel(string? category) => category switch
    {
        "stimulant" => "Стимулант",
        "depressant" => "Депресант",
        "hallucinogen" => "Халюциноген",
        "dissociative" => "Дисоциатив",
        "opioid" => "Опиоид",
        "cannabinoid" => "Канабиноид",
        "general" => "Общо",
        _ => "Друго",
    };
}
