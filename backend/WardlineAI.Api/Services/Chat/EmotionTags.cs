namespace WardlineAI.Api.Services.Chat;

// WardlineAI's fixed emotion taxonomy (TASK-034), mirrored from
// ai-service/app/emotion_labels.py's EMOTION_TAGS so the two sides of the
// classify-emotion contract cannot quietly drift apart. Used here to
// validate that every dialogue response bank (see ResponseBankRepository)
// actually covers every tag the classifier can return, and to name the
// fallback tag used when it cannot be reached at all.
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
