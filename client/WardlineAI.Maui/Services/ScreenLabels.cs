namespace WardlineAI.Maui.Services;

// Tab titles, in Bulgarian like the rest of the UI. Same arrangement as
// ModeLabels: one place, bound from XAML with {x:Static}, asserted by a test —
// a tab bar whose labels drift is a navigation bug, not a cosmetic one.
public static class ScreenLabels
{
    public const string Dashboard = "Начало";
    public const string Chat = "Чат";
    public const string Diary = "Дневник";
    public const string Progress = "Статистика";
    public const string Education = "Обучение";
    public const string Gamification = "Постижения";
    public const string Guidance = "Насоки";

    // Not a screen kind: SOS is the one entry point every screen carries.
    public const string Sos = "SOS";

    // Not a screen kind either: Safe Mode's status banner is the other piece
    // of chrome every screen carries, on the same terms as SOS — see
    // App.xaml's SosOverlayTemplate and SafeModeIndicator.
    public const string SafeModeActive = "Безопасен режим е включен";

    // The bottom tab that holds Progress and Gamification together in problem
    // mode. See AppShell.xaml for why those two share a tab.
    public const string Growth = "Напредък";

    public static string For(Screen screen) => screen switch
    {
        Screen.Dashboard => Dashboard,
        Screen.Chat => Chat,
        Screen.Diary => Diary,
        Screen.Progress => Progress,
        Screen.Education => Education,
        Screen.Gamification => Gamification,
        Screen.Guidance => Guidance,
        _ => throw new ArgumentOutOfRangeException(nameof(screen), screen, "Unknown screen."),
    };
}
