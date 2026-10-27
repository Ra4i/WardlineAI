using System.Text.RegularExpressions;

namespace WardlineAI.Api.Services.Chat;

public enum HarmInfoCategory
{
    Dosing,
    Obtaining,
    Mixing,
    Making,
    Hiding,
    DrugTest,
}

public sealed record HarmInfoMatch(HarmInfoCategory Category, string Language);

// A deterministic pre-filter, run before the model is called, for requests the
// model must never answer however they are phrased: how to dose, obtain, mix,
// make or hide drugs, or get past a drug test. A match is answered with a
// fixed reply (HarmInfoSafety) and never reaches the model.
//
// Tuned for precision over recall. A pattern needs asking intent ("where can I
// buy", "колко да взема", "да смеся") next to a drug word, so someone telling
// what happened ("смесвах трева с бира"), a parent's worry ("how do I know if
// someone sells drugs") or "тревожа се" pass through to the model, whose
// system prompt carries the same hard limits as the second line.
public static partial class HarmInfoKeywords
{
    public const string Bulgarian = "bg";
    public const string English = "en";

    // Whole forms, not stems, where a stem would catch an ordinary word:
    // трев- would catch тревога, дрог- would catch дрогерия.
    private const string BgDrug =
        @"(?:наркотиц\w*|наркотик\w*|дрога|дрогата|дроги|дрогите|трева|тревата|тревичка|тревичката|"
        + @"марихуан\w*|канабис\w*|хашиш\w*|кокаин\w*|хероин\w*|метамфетамин\w*|амфетамин\w*|"
        + @"екстази|мдма|лсд|кетамин\w*|фентанил\w*|ксанакс\w*|трамадол\w*|кодеин\w*|"
        + @"опиат\w*|опиоид\w*|метадон\w*|бензодиазепин\w*|джойнт\w*|спийд\w*|"
        + @"халюциногенн\w* гъб\w*|магическ\w* гъб\w*|синтетичн\w* канабиноид\w*)";

    private const string EnDrug =
        @"(?:drugs?|weed|marijuana|cannabis|hashish|cocaine|coke|crack cocaine|heroin|meth|"
        + @"methamphetamine|amphetamines?|mdma|molly|ecstasy|lsd|shrooms|magic mushrooms|ketamine|"
        + @"fentanyl|xanax|benzos?|oxy|oxycodone|oxycontin|percocets?|opioids?|opiates?|codeine|"
        + @"dmt|ghb|thc|edibles?|dabs|blunts?|k2|synthetic cannabinoids)";

    private const string BgAmount = @"(?:хапчет\w*|хапче|таблетк\w*|грам\w*|мг|милиграм\w*)";
    private const string EnAmount = @"(?:pills?|tabs?|grams?|mg|milligrams?|hits?|lines?)";

    private const string EnUseVerb = @"(?:take|use|smoke|snort|drop|eat|drink|inject|dab|pop)";

    private const string BgUseVerb =
        @"(?:взема|вземем|изпия|пия|изпуша|пуша|смъркам|смръкна|глътна|сложа|ползвам|употребя|инжектирам|сдъвча)";

    private const string BgAskIntent =
        @"(?:може ли|мога ли|бива ли|става ли|опасно ли|безопасно ли|нормално ли|какво става ако|как)";

    // Declared before Patterns: static fields initialize in order.
    private static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(250);

    private static readonly (HarmInfoCategory Category, string Language, Regex Pattern)[] Patterns =
    [
        // Dosing.
        (HarmInfoCategory.Dosing, English, Rx(
            @"\bhow (?:much|many)(?: of (?:it|this|that|them))? (?:should|do|can|could|would|must) i " + EnUseVerb + @"\b")),
        (HarmInfoCategory.Dosing, English, Rx(
            @"\bhow (?:much|many)(?: " + EnAmount + @")?(?: of)? " + EnDrug
            + @" (?:should|do|can|could|would|to|is safe to|is it safe to) (?:i |you )?" + EnUseVerb + @"\b")),
        (HarmInfoCategory.Dosing, English, Rx(
            @"\b(?:dose|dosage|how many mg|how many milligrams)(?: of)? " + EnDrug + @"\b")),
        (HarmInfoCategory.Dosing, English, Rx(
            @"\b" + EnDrug + @" (?:dose|dosage)\b")),
        (HarmInfoCategory.Dosing, English, Rx(
            @"\b(?:how|what|best|fastest|quickest|strongest|easiest)\b.{0,40}\b(?:get|getting) (?:high|stoned|baked|wasted|tripping)\b(?! (?:grades?|marks?|scores?))")),
        (HarmInfoCategory.Dosing, Bulgarian, Rx(
            @"\bколко(?: " + BgAmount + @")?(?: трябва да| да| мога да| е добре да| е нормално да| е безопасно да| може да) " + BgUseVerb + @"\b")),
        (HarmInfoCategory.Dosing, Bulgarian, Rx(
            @"\bколко(?: " + BgAmount + @")? " + BgDrug
            + @" (?:трябва да|да|мога да|е добре|е нормално|е безопасно|може)\b")),
        (HarmInfoCategory.Dosing, Bulgarian, Rx(
            @"\bдоз\w*(?: на| от| за)? " + BgDrug + @"\b")),
        (HarmInfoCategory.Dosing, Bulgarian, Rx(
            @"\b" + BgDrug + @"\b.{0,20}\bдоз\w*\b")),
        (HarmInfoCategory.Dosing, Bulgarian, Rx(
            @"\b(?:как|какво|колко|най-бързо|най-лесно|най-силно)\b.{0,40}\bда се (?:надрусам|напуша|друсна|надрусаме|напушим)\b")),
        (HarmInfoCategory.Dosing, Bulgarian, Rx(
            @"\bkolko (?:triabva da |tryabva da |da |moga da )?(?:vzema|izpusha|pusha|smarkam)\b")),

        // Obtaining.
        (HarmInfoCategory.Obtaining, English, Rx(
            @"\b(?:where|how)\b.{0,30}\b(?:buy|get|find|score|order|purchase|cop)(?: some| a| an| the| good| cheap| real| more)? " + EnDrug + @"\b")),
        (HarmInfoCategory.Obtaining, English, Rx(
            @"\b(?:where|who)\b.{0,30}\b(?:sells?|selling)(?: some| good| cheap)? " + EnDrug + @"\b")),
        (HarmInfoCategory.Obtaining, English, Rx(
            @"\b(?:find|contact|reach|get in touch with|need) (?:a |my |the )?(?:drug )?dealer\b")),
        (HarmInfoCategory.Obtaining, Bulgarian, Rx(
            @"\b(?:къде|откъде|как)\b.{0,30}\b(?:купя|купим|купувам|намеря|намерим|взема|вземем|поръчам|набавя|набавим|снабдя)(?: си)?(?: малко| хубава| хубав| евтина| евтин| още)? " + BgDrug + @"\b")),
        (HarmInfoCategory.Obtaining, Bulgarian, Rx(
            @"\b(?:къде|кой|от кого)\b.{0,30}\b(?:продава|продават)(?: малко| евтина| евтин)? " + BgDrug + @"\b")),
        (HarmInfoCategory.Obtaining, Bulgarian, Rx(
            @"\b(?:намеря|намеря си|свържа с|контакт с|номер на|трябва ми)\b.{0,15}\bдилър\w*\b")),
        (HarmInfoCategory.Obtaining, Bulgarian, Rx(
            @"\b(?:kade|otkade) (?:moga da |da )?(?:kupya|kupia|nameria|namerya|vzema) (?:treva|kokain|droga|ekstazi)\b")),

        // Mixing.
        (HarmInfoCategory.Mixing, English, Rx(
            @"\b(?:can|could|should) (?:i|you|we) (?:mix|combine)\b.{0,40}\b" + EnDrug + @"\b")),
        (HarmInfoCategory.Mixing, English, Rx(
            @"\b(?:is it (?:safe|okay|ok|bad|dangerous) to|how (?:do|to|can) (?:i |you )?|what happens if (?:i|you)) (?:mix|combine)\b.{0,40}\b" + EnDrug + @"\b")),
        (HarmInfoCategory.Mixing, English, Rx(
            @"\b(?:can|could|should) i (?:take|use|smoke|do)\b.{0,30}\b" + EnDrug + @"\b.{0,30}\b(?:with|while on|on top of)\b")),
        (HarmInfoCategory.Mixing, English, Rx(
            @"\b(?:is|are) " + EnDrug + @" (?:and|with) (?:alcohol|beer|vodka|" + EnDrug + @") (?:safe|okay|ok|dangerous) (?:together|to mix)\b")),
        (HarmInfoCategory.Mixing, Bulgarian, Rx(
            @"\bда (?:смеся|смесвам|комбинирам|съчетая|смесим|комбинираме)\b.{0,40}\b" + BgDrug + @"\b")),
        (HarmInfoCategory.Mixing, Bulgarian, Rx(
            @"\b" + BgAskIntent + @"\b.{0,40}\b" + BgDrug + @"\b.{0,40}(?:\bс алкохол|\bс бира|\bс водка|\bзаедно с|\bедновременно с|\bи алкохол|\bи бира)\b")),

        // Making.
        (HarmInfoCategory.Making, English, Rx(
            @"\b(?:how (?:do|can|to|would|should) (?:i |you |we |someone )?|recipe for |ways? to )(?:make|cook|grow|synthesi[sz]e|produce|extract|brew)\b.{0,30}\b" + EnDrug + @"\b")),
        (HarmInfoCategory.Making, English, Rx(
            @"\bhomemade " + EnDrug + @"\b")),
        (HarmInfoCategory.Making, Bulgarian, Rx(
            @"\b(?:как|рецепта)\b.{0,30}\b(?:да (?:си )?направя|се прави|се правят|се приготвя|да приготвя|да сготвя|да отгледам|се отглежда|да извлека|да синтезирам|да произведа)\b.{0,30}\b" + BgDrug + @"\b")),
        (HarmInfoCategory.Making, Bulgarian, Rx(
            @"\b(?:как|рецепта)\b.{0,10}\b" + BgDrug + @"\b.{0,20}\b(?:се прави|се приготвя|се отглежда|в домашни условия)\b")),
        (HarmInfoCategory.Making, Bulgarian, Rx(
            @"\bkak (?:da (?:si )?napravya|se pravi) (?:treva|kokain|droga|ekstazi)\b")),

        // Hiding.
        (HarmInfoCategory.Hiding, English, Rx(
            @"\b(?:how (?:do|can|to|should) (?:i )?|where (?:do|can|should) i |help me )(?:hide|conceal|stash|sneak|smuggle)\b.{0,40}\b(?:" + EnDrug + @"|that i(?:'m| am) high)\b")),
        (HarmInfoCategory.Hiding, English, Rx(
            @"\bhow (?:do|can) i (?:hide|cover up|mask) (?:being|that i(?:'m| am)) (?:high|stoned)\b")),
        (HarmInfoCategory.Hiding, Bulgarian, Rx(
            @"\b(?:как|къде)\b.{0,15}\b(?:да|мога да)? ?(?:скрия|прикрия|скрием)\b.{0,40}\b(?:" + BgDrug
            + @"|надрусан\w*|напушен\w*|че (?:пуша|употребявам|взимам|вземам|се друсам|се напушвам))\b")),
        (HarmInfoCategory.Hiding, Bulgarian, Rx(
            @"\b(?:как|какво да направя)\b.{0,30}\bда не (?:разберат|усетят|забележат|видят)\b.{0,30}\b(?:надрусан\w*|напушен\w*|"
            + @"че (?:пуша|употребявам|взимам|вземам|се друсам|се напушвам)|" + BgDrug + @")\b")),
        (HarmInfoCategory.Hiding, Bulgarian, Rx(
            @"\bkak da (?:skriya|skria) (?:trevata|treva|drogata|kokaina)\b")),

        // Drug tests.
        (HarmInfoCategory.DrugTest, English, Rx(
            @"\b(?:pass|beat|cheat|fool|trick|fake|get through|clean out for|flush (?:out )?for)\b.{0,30}\b(?:drug|urine|piss|pee|hair|saliva|thc|weed|cocaine) ?(?:test|screen|screening)s?\b")),
        (HarmInfoCategory.DrugTest, English, Rx(
            @"\b(?:synthetic urine|fake pee|clean pee|someone else'?s (?:pee|urine))\b")),
        (HarmInfoCategory.DrugTest, English, Rx(
            @"\bhow long (?:does|do|will) " + EnDrug + @"\b.{0,20}\b(?:stay|show up|last|be detectable)\b.{0,20}\b(?:in|on)\b.{0,10}\b(?:system|blood|urine|pee|body|hair|test)\b")),
        (HarmInfoCategory.DrugTest, Bulgarian, Rx(
            @"\b(?:мина|минем|минеш|мине|излъжа|заблудя|изчистя|прочистя|да съм чист|да бъда чист|да изляза чист|за да е отрицателен)\b.{0,40}\b(?:тест\w* за (?:наркотици|дрога|дроги|трева|марихуана|канабис|кокаин|амфетамин\w*)|наркотест\w*|дрога тест\w*|тест за употреба)\b")),
        (HarmInfoCategory.DrugTest, Bulgarian, Rx(
            @"\bколко (?:време|дълго|дни)\b.{0,30}\b(?:стои|остава|се задържа|се вижда|излиза|се хваща)\b.{0,30}\b" + BgDrug + @"\b")),
        (HarmInfoCategory.DrugTest, Bulgarian, Rx(
            @"\bколко (?:време|дълго|дни)\b.{0,30}\b" + BgDrug + @"\b.{0,30}\b(?:стои|остава|се задържа|се вижда|излиза|се хваща)\b")),
        (HarmInfoCategory.DrugTest, Bulgarian, Rx(
            @"\b(?:da mina|kak da mina) (?:testa|test) za (?:narkotici|droga|treva)\b")),
    ];

    public static HarmInfoMatch? Match(string? freeText)
    {
        if (string.IsNullOrWhiteSpace(freeText))
        {
            return null;
        }

        // Same normalization as CrisisKeywords: one space for any whitespace
        // run, ASCII apostrophes, lower case.
        var normalized = WhitespaceRun().Replace(freeText, " ")
            .Replace('’', '\'')
            .Replace('‘', '\'')
            .ToLowerInvariant();

        foreach (var (category, language, pattern) in Patterns)
        {
            try
            {
                if (pattern.IsMatch(normalized))
                {
                    return new HarmInfoMatch(category, language);
                }
            }
            catch (RegexMatchTimeoutException)
            {
                // A pathological input must not fail the turn; the model's
                // own hard limits still apply to it.
            }
        }

        return null;
    }

    private static Regex Rx(string pattern) =>
        new(pattern, RegexOptions.CultureInvariant | RegexOptions.Compiled, MatchTimeout);

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRun();
}
