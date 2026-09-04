namespace WardlineAI.Api.Entities;

// The two scales a diary entry is measured on, and what counts as a plausible
// value on each.
//
// They live here rather than as attributes on a request DTO because TASK-015's
// pattern analysis and TASK-016's progress screen both have to know what a 3
// means. One definition, read by the validator and by anything that later
// interprets a stored row.
public static class DiaryScales
{
    // How the day felt. 1 is the worst day, 5 the best.
    //
    // Five points, not ten: a diary answered every day has to be answerable in
    // seconds, and the difference between a 6 and a 7 out of ten is not a
    // distinction anyone makes reliably about their own mood.
    public const int MoodMin = 1;
    public const int MoodMax = 5;

    // How strong the urge was. 0 is none at all, 10 is the worst it gets.
    //
    // Starts at zero because "no craving today" is the answer this feature most
    // wants to be able to record, and a scale starting at 1 cannot say it.
    public const int CravingMin = 0;
    public const int CravingMax = 10;

    public static bool IsPlausibleMood(int value) => value is >= MoodMin and <= MoodMax;

    public static bool IsPlausibleCraving(int value) => value is >= CravingMin and <= CravingMax;
}
