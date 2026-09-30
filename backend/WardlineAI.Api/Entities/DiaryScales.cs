namespace WardlineAI.Api.Entities;

public static class DiaryScales
{
    public const int MoodMin = 1;
    public const int MoodMax = 5;

    public const int CravingMin = 0;
    public const int CravingMax = 10;

    public static bool IsPlausibleMood(int value) => value is >= MoodMin and <= MoodMax;

    public static bool IsPlausibleCraving(int value) => value is >= CravingMin and <= CravingMax;
}
