namespace WardlineAI.Maui.Services.Chat;

// Friend-mode chat's wording, in Bulgarian like the rest of the UI. Same
// arrangement as GamificationLabels: one source, asserted by a test where the
// wording is logic rather than layout. Kept apart from ChatLabels above,
// which belongs to TASK-018/TASK-020's real problem/parent chat — this
// screen is the same KIND of screen but has no persona or flow of its own
// yet, and no owning task to credit for one (see FriendChatPanel).
public static class FriendChatLabels
{
    public const string Title = "Чат";

    // Shown while there is nothing else to say — see FriendChatPanel. Points
    // to SOS rather than to a task, since unlike GamificationLabels.EmptyState
    // this screen has no task already building the data behind it.
    public const string EmptyState =
        "Още няма данни. Чатът за приятели ще се появи скоро. Ако имаш нужда от помощ сега, натисни SOS.";
}
