using WardlineAI.Api.Entities;

namespace WardlineAI.Api.Services;

// What a user gets when the AI service cannot produce a plan.
//
// The rule this exists for: never an empty plan screen. Someone who has just
// answered twelve questions about their drug use and how they feel is owed
// something concrete to do, and "we could not generate your plan" is not that.
//
// Deliberately small and deliberately safe. These tasks are the ones that are
// right for anyone in any mode at any risk level — they do not assume the user
// uses anything, do not assume they are the one at risk, and none of them can
// do harm if the assessment was wrong. Personalisation is what the AI service
// adds; this is the floor beneath it.
//
// Kept here rather than in the AI service on purpose: a fallback that lives in
// the service that just failed is not a fallback.
public static class FallbackPlan
{
    // Matches the AI service's PLAN_DAYS. Not shared with it by anything but
    // this comment, because the point of the fallback is to need nothing from
    // over there.
    private const int Days = 7;

    private static readonly IReadOnlyList<GeneratedPlanTask> Tasks =
    [
        new GeneratedPlanTask(
            "fallback-talk-to-one-person",
            "Говори с един човек днес",
            "Само един. Може да е приятел, роднина или учител — за каквото и да е.",
            "connection",
            null,
            0),
        new GeneratedPlanTask(
            "fallback-move-20-minutes",
            "Раздвижи се 20 минути",
            "Ходене, колело, каквото ти е под ръка. Броят се и 20 минути пеша.",
            "body",
            null,
            1),
        new GeneratedPlanTask(
            "fallback-write-three-lines",
            "Запиши три реда в дневника",
            "Как мина денят. Три реда стигат — никой друг няма да ги чете.",
            "reflection",
            null,
            2),
        new GeneratedPlanTask(
            "fallback-sleep-earlier",
            "Легни един час по-рано тази вечер",
            "Телефонът остава в другата стая. Утрото е различно, когато си спал.",
            "routine",
            null,
            3),
    ];

    // The title says a plan, not an apology. The user does not need to know
    // which service was unavailable, and telling them would only make a working
    // list of tasks look broken.
    private const string Title = "Първата крачка";

    public static GeneratedPlan For(string level, UserMode mode) =>
        new(Title, level, UserModes.ToWire(mode), Days, Tasks);
}
