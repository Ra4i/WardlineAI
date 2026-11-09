using WardlineAI.Api.Entities.Profile;

namespace WardlineAI.Api.Services.Chat;

public static class CrisisSafety
{
    public const string PsychologistPointer =
        "Ако си в непосредствена опасност, моля свържи се веднага на спешен номер " +
        "112 или с национална телефонна линия за психологическа подкрепа. Искаш ли " +
        "да продължим да говорим, докато потърсиш помощ?";

    public const string ParentPointer =
        "Ако смяташ, че животът или здравето на детето ти е в непосредствена " +
        "опасност, свържи се веднага на спешен номер 112 или потърси спешна помощ. " +
        "Искаш ли да продължим да говорим, докато потърсиш помощ?";

    // Window for holding back a repeat pointer. Must span more than one turn:
    // a suppressed turn carries no pointer, so a one-turn lookback would
    // replay it on the very next message.
    public const int PointerCooldownTurns = 4;

    // Whether a reply carries the pointer. The pointer is always the tail of
    // the message it was added to. Content is encrypted at rest, so what a
    // turn stores is this answer, in messages.contains_crisis_pointer; this
    // is also how ChatContentBackfill fills that column for older replies.
    public static bool ContainsPointer(string? assistantMessage) =>
        assistantMessage is not null
        && (assistantMessage.EndsWith(PsychologistPointer, StringComparison.Ordinal)
            || assistantMessage.EndsWith(ParentPointer, StringComparison.Ordinal));

    public static string PointerFor(UserMode? mode) => mode switch
    {
        UserMode.Parent => ParentPointer,
        _ => PsychologistPointer,
    };

    // The pointer is appended in code, never trusted to bank text. It is
    // skipped only when the classifier alone re-flagged a message shortly
    // after the pointer was shown; any keyword hit always re-shows it.
    public static string EnsureCrisisPointer(
        string reply, bool crisisDetected, UserMode? mode,
        bool pointerShownLastTurn = false, bool keywordCrisis = true)
    {
        if (!crisisDetected || (pointerShownLastTurn && !keywordCrisis))
        {
            return reply;
        }

        var pointer = PointerFor(mode);

        return string.IsNullOrEmpty(reply) ? pointer : $"{reply}\n\n{pointer}";
    }
}
