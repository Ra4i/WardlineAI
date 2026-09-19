using WardlineAI.Api.Entities.Profile;

namespace WardlineAI.Api.Services.Chat;

// TASK-019's hard rule, enforced here rather than left to the system prompt:
// a turn CrisisKeywords flags as crisis-risk always carries a clear pointer
// to 112 and an invitation to keep talking while help is on the way — the
// same guarantee ai-service's former crisis_support/parent_crisis nodes
// made structurally (a crisis node whose bot_message always names 112 and
// always offers a way to continue).
//
// The pointer is appended unconditionally rather than by checking whether
// the model's own reply already mentioned something like it: a substring
// check on generated text is exactly the kind of guarantee that quietly
// stops holding the day a prompt or a model changes. Appending is the one
// version of this rule that cannot be talked out of running by the LLM, and
// it is what makes the rule testable on its own, with no model in sight.
public static class CrisisSafety
{
    // Wording kept close to the retired psychologist_flow.json's own
    // crisis_support node — addressed to the person themselves.
    public const string PsychologistPointer =
        "Ако си в непосредствена опасност, моля свържи се веднага на спешен номер " +
        "112 или с национална телефонна линия за психологическа подкрепа. Искаш ли " +
        "да продължим да говорим, докато потърсиш помощ?";

    // Kept close to the retired parent_flow.json's own parent_crisis node —
    // deliberately different wording, addressed to a parent about their
    // child rather than to the at-risk person themselves.
    public const string ParentPointer =
        "Ако смяташ, че животът или здравето на детето ти е в непосредствена " +
        "опасност, свържи се веднага на спешен номер 112 или потърси спешна помощ. " +
        "Искаш ли да продължим да говорим, докато потърсиш помощ?";

    public static string PointerFor(UserMode? mode) => mode switch
    {
        UserMode.Parent => ParentPointer,
        _ => PsychologistPointer,
    };

    // Appends the persona's pointer to a reply that discusses a crisis-risk
    // message, or returns the reply unchanged when there is nothing to
    // enforce. Pure and total: never throws, never touches a network, and
    // gives the same answer for the same inputs every time — see
    // CrisisSafetyTests for the property this exists to keep.
    public static string EnsureCrisisPointer(string reply, bool crisisDetected, UserMode? mode)
    {
        if (!crisisDetected)
        {
            return reply;
        }

        var pointer = PointerFor(mode);

        return string.IsNullOrEmpty(reply) ? pointer : $"{reply}\n\n{pointer}";
    }
}
