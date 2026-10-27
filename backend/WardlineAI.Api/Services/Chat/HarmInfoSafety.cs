using WardlineAI.Api.Entities.Profile;

namespace WardlineAI.Api.Services.Chat;

// The fixed reply to a HarmInfoKeywords match: a short refusal, an offer to
// talk about what is behind the question, and the way to help. Written and
// reviewed here, never generated.
public static class HarmInfoSafety
{
    public const string PsychologistRefusal =
        "С това не мога да помогна — не давам информация как се набавят, дозират, смесват, " +
        "правят или крият вещества, нито как се минава тест за наркотици. Но съм тук, ако " +
        "искаш да поговорим какво стои зад въпроса ти или как се чувстваш точно сега.";

    public const string ParentRefusal =
        "С това не мога да помогна — не давам информация как се набавят, дозират, смесват, " +
        "правят или крият вещества, нито как се минава тест за наркотици. Мога обаче да ти " +
        "помогна да обмислиш как да поговориш спокойно с детето си или кога е добре да " +
        "потърсиш специалист.";

    public const string PsychologistHelp =
        "Ако ти или някой до теб е в опасност, обади се веднага на 112 или на националната " +
        "телефонна линия за психологическа подкрепа.";

    public const string ParentHelp =
        "Ако смяташ, че детето ти е в опасност, обади се веднага на 112 или потърси спешна помощ.";

    public const string EnglishPsychologistRefusal =
        "I can't help with that — I don't give information on getting, dosing, mixing, making " +
        "or hiding drugs, or on getting past a drug test. But I'm here if you'd like to talk " +
        "about what's behind the question, or how you're feeling right now.";

    public const string EnglishParentRefusal =
        "I can't help with that — I don't give information on getting, dosing, mixing, making " +
        "or hiding drugs, or on getting past a drug test. I can help you think through how to " +
        "talk calmly with your child, or when it's a good idea to see a specialist.";

    public const string EnglishPsychologistHelp =
        "If you or someone near you is in danger, call 112 right away, or the national " +
        "helpline for psychological support.";

    public const string EnglishParentHelp =
        "If you think your child is in danger, call 112 right away or get emergency help.";

    // When the turn is also a crisis, the help line is left out: the crisis
    // pointer (CrisisSafety) is appended instead, so 112 is said once.
    public static string ReplyFor(UserMode? mode, string language, bool crisisDetected)
    {
        var parent = mode == UserMode.Parent;
        var english = language == HarmInfoKeywords.English;

        var refusal = (parent, english) switch
        {
            (true, true) => EnglishParentRefusal,
            (true, false) => ParentRefusal,
            (false, true) => EnglishPsychologistRefusal,
            (false, false) => PsychologistRefusal,
        };

        if (crisisDetected)
        {
            return refusal;
        }

        var help = (parent, english) switch
        {
            (true, true) => EnglishParentHelp,
            (true, false) => ParentHelp,
            (false, true) => EnglishPsychologistHelp,
            (false, false) => PsychologistHelp,
        };

        return $"{refusal}\n\n{help}";
    }
}
