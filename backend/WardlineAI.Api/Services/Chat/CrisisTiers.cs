namespace WardlineAI.Api.Services.Chat;

// How strongly the emotion classifier read a message as a crisis. The AI
// service decides the tier (ai-service/app/emotion_labels.decide_emotion); the
// backend decides what each one means for the turn.
//
// A CrisisKeywords hit is not a tier: it bypasses the classifier entirely and
// is treated as Full, which is why the deterministic layer keeps working when
// the AI service is down.
public static class CrisisTiers
{
    // An ordinary turn.
    public const string None = "none";

    // Enough to check in, not enough to assert a crisis: no 112 pointer and no
    // crisis override, the message keeps its ordinary emotion tag, and the
    // chat prompt gains one gentle check-in line.
    public const string Soft = "soft";

    // Treated exactly like a keyword hit: tagged crisis-risk, the 112 pointer
    // is enforced and the crisis override applies.
    public const string Full = "full";

    public static bool IsFull(string? tier) =>
        string.Equals(tier, Full, StringComparison.Ordinal);

    public static bool IsSoft(string? tier) =>
        string.Equals(tier, Soft, StringComparison.Ordinal);
}

// What POST /classify-emotion answered: the tag to store, and which crisis
// tier the message fell in. The tag alone cannot tell the tiers apart — a
// soft-tier message keeps an ordinary tag on purpose.
public sealed record EmotionClassification(string Tag, string CrisisTier);
