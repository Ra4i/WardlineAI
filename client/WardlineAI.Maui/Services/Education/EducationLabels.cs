namespace WardlineAI.Maui.Services.Education;

public static class EducationLabels
{
    public const string LoadFailed = "Материалите не можаха да се заредят.";
    public const string Retry = "Опитай отново";
    public const string Empty = "Засега няма материали за този режим.";
    public const string Uncategorised = "Друго";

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
        EducationContentTypes.Substance => "Вещество",
        _ => contentType,
    };
}
