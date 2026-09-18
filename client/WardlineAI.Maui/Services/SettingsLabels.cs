namespace WardlineAI.Maui.Services;

// The Settings screen's wording, in Bulgarian like the rest of the UI.
//
// Same arrangement as ModeLabels and ScreenLabels, for the same reason: the
// XAML binds these with {x:Static} rather than repeating the strings, and a
// test reads them without a device. A settings screen that drifts back into
// English is the kind of regression nobody files a bug for.
//
// The three mode options are deliberately NOT here — they live in ModeLabels,
// which is where the spec wording for a mode belongs whichever screen shows it.
public static class SettingsLabels
{
    public const string Title = "Настройки";

    // Field labels, in the order the screen shows them.
    public const string Mode = "Режим";
    public const string Language = "Език";
    public const string Notifications = "Известия";
    public const string SafeMode = "Стартирай в безопасен режим";
    public const string AppLock = "Заключване на приложението";

    // Not one of the five fields above — a link to its own screen, placed
    // after them rather than among them, so it does not disturb the field
    // order the spec pins (see SettingsScreenTests).
    public const string Privacy = "Поверителност и данни";

    // Same reasoning, same placement rule, for the section that repeats the
    // disclaimer's two statements read-only — see DisclaimerLabels for the
    // wording itself and TASK-006a for why there are two, not one.
    public const string About = "За приложението";

    // What a failure says, and the button that does something about it.
    //
    // Each names what did not happen rather than what went wrong: "could not
    // reach the server" is not something the person reading it can act on, and
    // the retry is the only action available either way.
    public const string LoadFailed = "Настройките не можаха да се заредят.";
    public const string SaveFailed = "Промяната не можа да се запази.";
    public const string ModeChangeFailed = "Режимът не можа да се промени.";

    // Saved, but the screen behind it did not open. Distinct from a failed save
    // because the change did happen — telling someone their choice was lost
    // when it was stored is the worse of the two mistakes.
    public const string ModeSavedButScreenFailed =
        "Режимът е запазен, но екранът не можа да се отвори.";

    public const string Retry = "Опитай отново";
}
