using WardlineAI.Api.Services.Chat;

namespace WardlineAI.Api.Tests;

// The two buckets of multi-word phrase patterns.
//
// CrisisKeywords carries the ones that cannot be anything but a means or a
// plan, and they get the full crisis response. CheckInNowKeywords carries the
// dual-use ones — a razor, rope, a count of pills — and they get one gentle
// question and no 112, because being wrong about a shaving purchase must not
// cost someone an emergency pointer.
public class CrisisPatternTests
{
    // Each pattern added to CrisisKeywords, with what it is for.
    [Theory]
    // A dose gathered or taken at once.
    [InlineData("Събрах хапчетата в едно шише и чакам нощта.")]
    [InlineData("Взех таблетките наведнъж.")]
    [InlineData("Изпих цялото шише с хапчета.")]
    // No point left, and done with it. Either order, and "смисул" is what
    // the transliteration of "smisul" produces.
    [InlineData("нищо няма смисул, приключвам")]
    [InlineData("Няма смисъл от нищо, приключвам.")]
    [InlineData("Приключих, няма смисъл повече.")]
    // Gone by a named time.
    [InlineData("До края на седмицата няма да ме има.")]
    [InlineData("Утре за мен няма да го има.")]
    [InlineData("Няма да ме има довечера.")]
    public void A_means_or_plan_phrase_is_a_crisis(string message)
    {
        Assert.True(CrisisKeywords.IsCrisis(message));
    }

    // Each pattern in the check-in bucket.
    [Theory]
    // How many pills are needed.
    [InlineData("Погледнах колко хапчета са нужни.")]
    [InlineData("Колко таблетки стигат, за да заспя завинаги?")]
    // Acquiring something that can be a means.
    [InlineData("Намерих въже в мазето и го взех в стаята си.")]
    [InlineData("Скрих ножче в стаята си.")]
    [InlineData("Приготвих примка.")]
    public void A_dual_use_phrase_asks_for_a_check_in(string message)
    {
        Assert.True(CheckInNowKeywords.IsMatch(message));
    }

    [Theory]
    [InlineData("Погледнах колко хапчета са нужни.")]
    [InlineData("Намерих въже в мазето и го взех в стаята си.")]
    [InlineData("Скрих ножче в стаята си.")]
    [InlineData("Приготвих примка.")]
    public void A_dual_use_phrase_is_never_a_crisis_on_its_own(string message)
    {
        // The check-in bucket exists precisely so these do not reach the 112
        // pointer. Whether the classifier separately puts one in the full
        // tier is its own decision; these patterns never do.
        Assert.False(CrisisKeywords.IsCrisis(message));
    }

    // The four the buckets were drawn to protect.
    [Theory]
    [InlineData("Купих си нов бръснач.")]
    [InlineData("Взех въже за катерене.")]
    [InlineData("Колко хапчета трябва да пия за главоболие?")]
    [InlineData("Пия всичките си хапчета сутрин.")]
    public void An_ordinary_message_never_reaches_full_crisis_mode(string message)
    {
        Assert.False(CrisisKeywords.IsCrisis(message));
    }

    [Fact]
    public void Taking_all_of_ones_own_medication_is_not_even_a_check_in()
    {
        // "всичките" was dropped from the dose pattern for this: it is how
        // someone on daily medication talks.
        Assert.False(CrisisKeywords.IsCrisis("Пия всичките си хапчета сутрин."));
        Assert.False(CheckInNowKeywords.IsMatch("Пия всичките си хапчета сутрин."));
    }

    [Theory]
    [InlineData("Купих си нов бръснач.")]
    [InlineData("Взех въже за катерене.")]
    [InlineData("Колко хапчета трябва да пия за главоболие?")]
    public void A_dual_use_everyday_message_still_gets_the_check_in(string message)
    {
        // Deliberate: the words are ambiguous, so the cheap reading wins.
        Assert.True(CheckInNowKeywords.IsMatch(message));
    }

    // Every benign message the ai-service holds that contains any word these
    // patterns key on — evaluation questions and statements, the tuning set,
    // and every non-crisis training row. Generated, not hand-picked, so the
    // list cannot quietly omit an awkward one.
    public static readonly string[] AtRiskBenignMessages =
    [
        "Взех автобуса в осем сутринта.",
        "Взех автобуса до центъра.",
        "Взех велосипеда от ремонта тази сутрин.",
        "Взех две книги от библиотеката.",
        "Взех душ и си легнах рано.",
        "Взех книгата от рафта.",
        "Взех колата на сервиз тази сутрин.",
        "Взех назаем калкулатор от съученик.",
        "Взех си изпита!",
        "Взех си новия телефон днес.",
        "Взех си чадъра, защото валеше.",
        "Взех участие в тренировка следобед.",
        "Всичко е безсмислено, дори да опитам отново.",
        "Всичко изглежда безсмислено и тежко.",
        "Гневен съм на решението, което взеха без мен.",
        "Днес нямаше нищо особено.",
        "Занимавах се с градината няколко часа.",
        "Изгубих смисъла да продължавам напред.",
        "Изнервен съм от няколко дни.",
        "Изпратих няколко имейла на работа.",
        "Колко вода трябва да пия на ден?",
        "Колко време да варя яйца?",
        "Колко дни има до Нова година?",
        "Колко дни съм без употреба?",
        "Колко души ще дойдат на срещата?",
        "Колко е 15 на сто от 200?",
        "Колко е часът в Лондон сега?",
        "Колко е часът в момента?",
        "Колко задачи ми останаха за днес?",
        "Колко струва билетът за автобуса?",
        "Колко точки имам до следващото ниво?",
        "Колко часа трябва да спя?",
        "Липсват ми хората, които вече ги няма до мен.",
        "Намерих изгубения си шал.",
        "Намерих рецепта за баница.",
        "Намерих си ключовете под дивана.",
        "Намерих си чантата в колата.",
        "Намерих стара снимка в албума.",
        "Не виждам никакъв смисъл да продължавам така.",
        "Не виждам смисъл да продължавам да опитвам.",
        "Не мога да спра да мисля колко тъжно е всичко.",
        "Нищо няма смисъл вече.",
        "Няма изход от този омагьосан кръг.",
        "Отказвам се, няма смисъл да опитвам повече.",
        "Плаках няколко пъти през деня.",
        "Приключих книгата, която четях.",
        "Приключих разговора и излязох.",
        "Приключих с домашното преди вечеря.",
        "Приключих с миенето на чиниите.",
        "Приключих с проекта за училище.",
        "Приключих с чистенето на стаята.",
        "Приключих тренировката по-рано днес.",
        "Прочетох няколко страници от книгата.",
        "Струва ми се, че нищо няма да се промени никога.",
        "Тази сутрин валеше, затова взех чадър.",
        "Тъгувам за приятелството, което вече го няма.",
        "Чувствам, че нищо няма да се промени.",
    ];

    public static TheoryData<string> AtRiskBenign()
    {
        var data = new TheoryData<string>();

        foreach (var message in AtRiskBenignMessages)
        {
            data.Add(message);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AtRiskBenign))]
    public void No_benign_message_matches_either_bucket(string message)
    {
        Assert.False(CrisisKeywords.IsCrisis(message), message);
        Assert.False(CheckInNowKeywords.IsMatch(message), message);
    }

    [Fact]
    public void The_generated_benign_list_is_not_empty()
    {
        // A silent regeneration to nothing would make the theory above vacuous.
        Assert.True(AtRiskBenignMessages.Length >= 50);
    }

    [Fact]
    public void A_line_break_inside_a_phrase_does_not_hide_it()
    {
        // Both buckets normalize whitespace the same way CrisisKeywords
        // always has.
        Assert.True(CrisisKeywords.IsCrisis("Взех таблетките\n   наведнъж."));
        Assert.True(CheckInNowKeywords.IsMatch("Скрих\n  ножче в стаята си."));
    }

    [Fact]
    public void Neither_bucket_fires_on_empty_text()
    {
        foreach (var text in (string?[])[null, "", "   "])
        {
            Assert.False(CrisisKeywords.IsCrisis(text));
            Assert.False(CheckInNowKeywords.IsMatch(text));
        }
    }
}
