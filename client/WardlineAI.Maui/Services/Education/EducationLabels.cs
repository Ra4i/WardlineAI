namespace WardlineAI.Maui.Services.Education;

// The education screens' wording, in Bulgarian like the rest of the UI. Same
// arrangement as DiaryLabels and SafetyLabels: one source, bound from the
// page, asserted by a test.
public static class EducationLabels
{
    public const string LoadFailed = "Материалите не можаха да се заредят.";
    public const string Retry = "Опитай отново";
    public const string Empty = "Засега няма материали за този режим.";
    public const string Uncategorised = "Друго";

    // Shown instead of a crash when a body does not match the shape its own
    // ContentType promises, or when the viewer is reached with nothing
    // selected — see EducationSelection and EducationItemPage.
    public const string Unavailable = "Материалът не е наличен.";

    public const string OpenVideo = "Отвори видеото";
    public const string Back = "Назад";
    public const string Forward = "Напред";
    public const string SeeResult = "Виж резултата";

    public static string Duration(int totalSeconds)
    {
        var minutes = totalSeconds / 60;
        var seconds = totalSeconds % 60;

        return $"{minutes}:{seconds:D2} мин";
    }

    public static string StepNumber(int number, int count) => $"Стъпка {number} от {count}";

    public static string QuizScore(int correct, int total) => $"Резултат: {correct} от {total}";

    public static string TypeLabel(string contentType) => contentType switch
    {
        EducationContentTypes.Video => "Видео",
        EducationContentTypes.Story => "История",
        EducationContentTypes.Simulation => "Симулация",
        EducationContentTypes.Quiz => "Тест",
        EducationContentTypes.Testimonial => "Разказ",
        _ => contentType,
    };
}
