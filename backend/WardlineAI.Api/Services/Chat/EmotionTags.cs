namespace WardlineAI.Api.Services.Chat;

public static class EmotionTags
{
    public const string Neutral = "neutral";
    public const string Sad = "sad";
    public const string Anxious = "anxious";
    public const string Angry = "angry";
    public const string Hopeless = "hopeless";
    public const string Hopeful = "hopeful";
    public const string CrisisRisk = "crisis-risk";

    public static readonly IReadOnlyList<string> All =
    [
        Neutral, Sad, Anxious, Angry, Hopeless, Hopeful, CrisisRisk,
    ];
}
