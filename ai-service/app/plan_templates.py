"""The task template library ``/adapt-tasks`` selects from when it grows an
existing plan.

TASK-012's initial plan generation — which risk level gets how many tasks,
what a plan is titled, and the ranking that picks which templates make the
first cut — moved to the C# backend's
WardlineAI.Api.Services.ActionPlan.PlanGeneratorService, because it was never
AI: a deterministic template library and a documented ranking are business
logic this backend owns directly. That service keeps its own copy of the
templates relevant to an initial plan (see its own file for why, and
FallbackPlan.cs's older comment for the same reasoning applied once already).
What stays here is the library itself, because ``app/adaptation.py`` still
reads it to choose what to append to a plan that already exists — a genuinely
different selection problem (growing a plan by completion history, not
ranking one from a risk assessment), still this service's job.

The tone is fixed and deliberate. Every title is a thing a person could do
today, phrased the way a friend would say it — not a clinical instruction and
never a diagnosis. "Върви пеша една спирка по-рано" is a task. "Reduce
substance dependency" is not.

Templates are written in Bulgarian because that is what the app speaks.
"""

from dataclasses import dataclass
from typing import Final

from app import risk_taxonomy as taxonomy

# ---------------------------------------------------------------------------
# Modes and levels a plan is personalised for
# ---------------------------------------------------------------------------

# Matching UserModes in the C# backend: whose plan this is.
MODE_PROBLEM: Final[str] = "problem"
MODE_PARENT: Final[str] = "parent"
MODE_FRIEND: Final[str] = "friend"

MODES: Final[tuple[str, ...]] = (MODE_PROBLEM, MODE_PARENT, MODE_FRIEND)

# Risk levels come from risk_taxonomy, the vocabulary this service shares
# with the C# backend's ScoringService, so the two cannot disagree about what
# "high" is called.
LEVELS: Final[tuple[str, ...]] = taxonomy.LEVELS
ALL_LEVELS: Final[tuple[str, ...]] = LEVELS

# ---------------------------------------------------------------------------
# What a task is about
# ---------------------------------------------------------------------------

TAG_CONNECTION: Final[str] = "connection"
TAG_ROUTINE: Final[str] = "routine"
TAG_BODY: Final[str] = "body"
TAG_REFLECTION: Final[str] = "reflection"
TAG_ENVIRONMENT: Final[str] = "environment"
TAG_SUPPORT: Final[str] = "support"
TAG_LEARNING: Final[str] = "learning"

TAGS: Final[tuple[str, ...]] = (
    TAG_CONNECTION,
    TAG_ROUTINE,
    TAG_BODY,
    TAG_REFLECTION,
    TAG_ENVIRONMENT,
    TAG_SUPPORT,
    TAG_LEARNING,
)

# ---------------------------------------------------------------------------
# The shape of a batch adaptation appends
# ---------------------------------------------------------------------------

# At most this many tasks land on any one day, so a batch never piles five
# things onto today.
MAX_TASKS_PER_DAY: Final[int] = 1

# ---------------------------------------------------------------------------
# How much a task asks of someone
# ---------------------------------------------------------------------------

# Every template carries an effort, which adaptation reads: a week of
# completed tasks earns a harder next batch, a week of missed ones earns a
# gentler one.
#
# The scale is about activation, not about virtue. A stretch task is not a
# better task; it is one that costs more to start, so it is the wrong thing to
# hand someone who is already missing the gentle ones.
EFFORT_GENTLE: Final[int] = 1  # A few minutes, alone, nothing to arrange.
EFFORT_STEADY: Final[int] = 2  # An ordinary day's action, or one other person.
EFFORT_STRETCH: Final[int] = 3  # Courage, or a conversation that could go badly.

EFFORT_MIN: Final[int] = EFFORT_GENTLE
EFFORT_MAX: Final[int] = EFFORT_STRETCH


@dataclass(frozen=True)
class TaskTemplate:
    """One concrete action a plan can contain."""

    id: str

    # Short, concrete, doable today. This is what the user reads on the list.
    title: str

    # One sentence saying what it looks like in practice. Never a justification
    # and never a warning.
    description: str

    tag: str

    # The risk dimensions this task speaks to. Adaptation reads dimensions[0]
    # for the tasks it appends; PlanGeneratorService (C#) uses the full tuple
    # to rank an initial plan toward what an assessment flagged.
    dimensions: tuple[str, ...]

    # The levels and modes this task is appropriate for. Both are filters, not
    # preferences: a task not listed for a mode is never shown in it.
    levels: tuple[str, ...]
    modes: tuple[str, ...]

    # How much this task asks of someone; see the effort scale above.
    effort: int = EFFORT_STEADY


# The library. Order matters only as a deterministic tie-break between tasks
# that score equally, so a plan never changes between two identical requests.
TASK_TEMPLATES: Final[tuple[TaskTemplate, ...]] = (
    # ---- Mode: problem — the young person themselves ----------------------
    TaskTemplate(
        id="talk-to-one-person",
        title="Говори с един човек днес",
        description="Само един. Може да е приятел, брат, сестра или учител — за каквото и да е.",
        tag=TAG_CONNECTION,
        dimensions=(taxonomy.SOCIAL_CONTACTS, taxonomy.DEPRESSIVE_SYMPTOMS),
        levels=ALL_LEVELS,
        modes=(MODE_PROBLEM,),
        effort=EFFORT_STEADY,
    ),
    TaskTemplate(
        id="change-your-route",
        title="Смени маршрута си днес",
        description="Върви по друга улица до вкъщи. Дори една спирка по-рано върши работа.",
        tag=TAG_ENVIRONMENT,
        dimensions=(taxonomy.SUBSTANCE_USE_FREQUENCY,),
        levels=(taxonomy.LEVEL_MODERATE, taxonomy.LEVEL_HIGH),
        modes=(MODE_PROBLEM,),
        effort=EFFORT_GENTLE,
    ),
    TaskTemplate(
        id="avoid-one-place",
        title="Избягай от едно място тази седмица",
        description="Помисли къде най-често се случва. Този път мини покрай него.",
        tag=TAG_ENVIRONMENT,
        dimensions=(taxonomy.SUBSTANCE_USE_FREQUENCY, taxonomy.SOCIAL_CONTACTS),
        levels=(taxonomy.LEVEL_MODERATE, taxonomy.LEVEL_HIGH),
        modes=(MODE_PROBLEM,),
        effort=EFFORT_STRETCH,
    ),
    TaskTemplate(
        id="move-20-minutes",
        title="Раздвижи се 20 минути",
        description="Ходене, колело, каквото ти е под ръка. Броят се и 20 минути пеша.",
        tag=TAG_BODY,
        dimensions=(taxonomy.MENTAL_STATE, taxonomy.DEPRESSIVE_SYMPTOMS),
        levels=ALL_LEVELS,
        modes=(MODE_PROBLEM,),
        effort=EFFORT_STEADY,
    ),
    TaskTemplate(
        id="write-three-lines",
        title="Запиши три реда в дневника",
        description="Как мина денят. Три реда стигат — никой друг няма да ги чете.",
        tag=TAG_REFLECTION,
        dimensions=(taxonomy.MENTAL_STATE, taxonomy.DEPRESSIVE_SYMPTOMS),
        levels=ALL_LEVELS,
        modes=(MODE_PROBLEM,),
        effort=EFFORT_GENTLE,
    ),
    TaskTemplate(
        id="one-hour-earlier",
        title="Легни един час по-рано тази вечер",
        description="Телефонът остава в другата стая. Утрото е различно, когато си спал.",
        tag=TAG_ROUTINE,
        dimensions=(taxonomy.MENTAL_STATE, taxonomy.SCHOOL_PROBLEMS),
        levels=ALL_LEVELS,
        modes=(MODE_PROBLEM,),
        effort=EFFORT_STEADY,
    ),
    TaskTemplate(
        id="one-school-task",
        title="Свърши едно училищно задължение",
        description="Най-малкото, което си отлагал. Едно е достатъчно за днес.",
        tag=TAG_ROUTINE,
        dimensions=(taxonomy.SCHOOL_PROBLEMS,),
        levels=(taxonomy.LEVEL_LOW, taxonomy.LEVEL_MODERATE),
        modes=(MODE_PROBLEM,),
        effort=EFFORT_STEADY,
    ),
    TaskTemplate(
        id="eat-with-family",
        title="Яж веднъж заедно със семейството",
        description="Едно ядене на масата, без телефони. Не е нужно да се говори за нищо тежко.",
        tag=TAG_CONNECTION,
        dimensions=(taxonomy.FAMILY_ENVIRONMENT,),
        levels=(taxonomy.LEVEL_LOW, taxonomy.LEVEL_MODERATE),
        modes=(MODE_PROBLEM,),
        effort=EFFORT_STEADY,
    ),
    TaskTemplate(
        id="tell-one-adult",
        title="Кажи на един възрастен, на когото вярваш",
        description="Родител, роднина, учител, треньор. Не е нужно да казваш всичко наведнъж.",
        tag=TAG_SUPPORT,
        dimensions=(taxonomy.FAMILY_ENVIRONMENT, taxonomy.DEPRESSIVE_SYMPTOMS),
        levels=(taxonomy.LEVEL_HIGH,),
        modes=(MODE_PROBLEM,),
        effort=EFFORT_STRETCH,
    ),
    TaskTemplate(
        id="save-a-helpline",
        title="Запиши си един телефон за помощ",
        description="Запази го в телефона си днес, за да го има, когато потрябва.",
        tag=TAG_SUPPORT,
        dimensions=(taxonomy.DEPRESSIVE_SYMPTOMS, taxonomy.MENTAL_STATE),
        levels=(taxonomy.LEVEL_HIGH,),
        modes=(MODE_PROBLEM,),
        effort=EFFORT_GENTLE,
    ),
    TaskTemplate(
        id="plan-one-evening",
        title="Планирай едно вечерно занимание",
        description=(
            "Нещо, което правиш вместо. Филм, тренировка, разходка — реши го предварително."
        ),
        tag=TAG_ROUTINE,
        dimensions=(taxonomy.SUBSTANCE_USE_FREQUENCY, taxonomy.SOCIAL_CONTACTS),
        levels=(taxonomy.LEVEL_MODERATE, taxonomy.LEVEL_HIGH),
        modes=(MODE_PROBLEM,),
        effort=EFFORT_STEADY,
    ),
    TaskTemplate(
        id="read-one-article",
        title="Прочети един кратък материал",
        description="Пет минути четене в раздел Обучение. Само едно нещо, което не си знаел.",
        tag=TAG_LEARNING,
        dimensions=(),
        levels=(taxonomy.LEVEL_LOW,),
        modes=(MODE_PROBLEM,),
        effort=EFFORT_GENTLE,
    ),
    TaskTemplate(
        id="keep-what-works",
        title="Запиши какво ти помага",
        description="Едно нещо, което вече ти действа добре. Ще ти трябва в по-тежък ден.",
        tag=TAG_REFLECTION,
        dimensions=(),
        levels=(taxonomy.LEVEL_LOW,),
        modes=(MODE_PROBLEM,),
        effort=EFFORT_GENTLE,
    ),
    # ---- Mode: parent -----------------------------------------------------
    TaskTemplate(
        id="parent-ask-open-question",
        title="Задай един отворен въпрос",
        description='Не "взимаш ли", а "как беше днес". Изслушай отговора докрай.',
        tag=TAG_CONNECTION,
        dimensions=(taxonomy.FAMILY_ENVIRONMENT,),
        levels=ALL_LEVELS,
        modes=(MODE_PARENT,),
        effort=EFFORT_STEADY,
    ),
    TaskTemplate(
        id="parent-eat-together",
        title="Организирай едно ядене заедно",
        description="Без телефони и без разпит. Присъствието върши повече от въпросите.",
        tag=TAG_ROUTINE,
        dimensions=(taxonomy.FAMILY_ENVIRONMENT,),
        levels=ALL_LEVELS,
        modes=(MODE_PARENT,),
        effort=EFFORT_STEADY,
    ),
    TaskTemplate(
        id="parent-listen-without-fixing",
        title="Изслушай веднъж, без да поправяш",
        description="Този път без съвет и без реакция. Само чуй какво казва.",
        tag=TAG_CONNECTION,
        dimensions=(taxonomy.FAMILY_ENVIRONMENT, taxonomy.MENTAL_STATE),
        levels=(taxonomy.LEVEL_MODERATE, taxonomy.LEVEL_HIGH),
        modes=(MODE_PARENT,),
        effort=EFFORT_STRETCH,
    ),
    TaskTemplate(
        id="parent-learn-signs",
        title="Прочети за признаците",
        description=(
            "Пет минути в раздел Обучение — какво е тревожно и какво е нормално за възрастта."
        ),
        tag=TAG_LEARNING,
        dimensions=(),
        levels=ALL_LEVELS,
        modes=(MODE_PARENT,),
        effort=EFFORT_GENTLE,
    ),
    TaskTemplate(
        id="parent-talk-to-school",
        title="Свържи се с класния ръководител",
        description="Един разговор за това как е в училище. Без обвинения, само информация.",
        tag=TAG_SUPPORT,
        dimensions=(taxonomy.SCHOOL_PROBLEMS,),
        levels=(taxonomy.LEVEL_MODERATE, taxonomy.LEVEL_HIGH),
        modes=(MODE_PARENT,),
        effort=EFFORT_STRETCH,
    ),
    TaskTemplate(
        id="parent-contact-specialist",
        title="Потърси специалист тази седмица",
        description="Психолог или консултант. Обаждането е достатъчно за първа стъпка.",
        tag=TAG_SUPPORT,
        dimensions=(taxonomy.DEPRESSIVE_SYMPTOMS, taxonomy.MENTAL_STATE),
        levels=(taxonomy.LEVEL_HIGH,),
        modes=(MODE_PARENT,),
        effort=EFFORT_STRETCH,
    ),
    TaskTemplate(
        id="parent-take-care-of-yourself",
        title="Отдели един час за себе си",
        description="Не можеш да помагаш от празно. Един час, който е само твой.",
        tag=TAG_BODY,
        dimensions=(),
        levels=ALL_LEVELS,
        modes=(MODE_PARENT,),
        effort=EFFORT_GENTLE,
    ),
    TaskTemplate(
        id="parent-agree-one-rule",
        title="Договорете едно правило заедно",
        description="Едно, което и двамата приемате. Заедно означава и той да каже нещо.",
        tag=TAG_ROUTINE,
        dimensions=(taxonomy.FAMILY_ENVIRONMENT, taxonomy.SUBSTANCE_USE_FREQUENCY),
        levels=(taxonomy.LEVEL_MODERATE, taxonomy.LEVEL_HIGH),
        modes=(MODE_PARENT,),
        effort=EFFORT_STRETCH,
    ),
    TaskTemplate(
        id="parent-note-what-changed",
        title="Запиши какво се промени",
        description="Едно нещо, което забелязваш тази седмица — добро или тревожно.",
        tag=TAG_REFLECTION,
        dimensions=(),
        levels=(taxonomy.LEVEL_LOW, taxonomy.LEVEL_MODERATE),
        modes=(MODE_PARENT,),
        effort=EFFORT_GENTLE,
    ),
    TaskTemplate(
        id="parent-know-the-friends",
        title="Опознай един от приятелите му",
        description="Кой е, откъде се знаят. Без проверка — просто интерес.",
        tag=TAG_CONNECTION,
        dimensions=(taxonomy.SOCIAL_CONTACTS,),
        levels=(taxonomy.LEVEL_MODERATE, taxonomy.LEVEL_HIGH),
        modes=(MODE_PARENT,),
        effort=EFFORT_STEADY,
    ),
    # ---- Mode: friend -----------------------------------------------------
    TaskTemplate(
        id="friend-check-in",
        title="Пиши му днес",
        description='Едно съобщение. "Как си?" е достатъчно начало.',
        tag=TAG_CONNECTION,
        dimensions=(taxonomy.SOCIAL_CONTACTS, taxonomy.DEPRESSIVE_SYMPTOMS),
        levels=ALL_LEVELS,
        modes=(MODE_FRIEND,),
        effort=EFFORT_GENTLE,
    ),
    TaskTemplate(
        id="friend-do-something-together",
        title="Направете нещо заедно тази седмица",
        description="Каквото правехте и преди. Не е нужно да е разговор за проблема.",
        tag=TAG_ROUTINE,
        dimensions=(taxonomy.SOCIAL_CONTACTS, taxonomy.SUBSTANCE_USE_FREQUENCY),
        levels=ALL_LEVELS,
        modes=(MODE_FRIEND,),
        effort=EFFORT_STEADY,
    ),
    TaskTemplate(
        id="friend-listen-without-judging",
        title="Изслушай без да съдиш",
        description="Без съвети и без лекции. Просто остани, докато говори.",
        tag=TAG_CONNECTION,
        dimensions=(taxonomy.MENTAL_STATE, taxonomy.DEPRESSIVE_SYMPTOMS),
        levels=(taxonomy.LEVEL_MODERATE, taxonomy.LEVEL_HIGH),
        modes=(MODE_FRIEND,),
        effort=EFFORT_STRETCH,
    ),
    TaskTemplate(
        id="friend-learn-what-helps",
        title="Прочети какво помага и какво не",
        description="Пет минути в раздел Обучение. Някои неща с добро намерение вредят.",
        tag=TAG_LEARNING,
        dimensions=(),
        levels=ALL_LEVELS,
        modes=(MODE_FRIEND,),
        effort=EFFORT_GENTLE,
    ),
    TaskTemplate(
        id="friend-tell-an-adult",
        title="Кажи на един възрастен",
        description="Това не е предателство. Има неща, които не се носят от един приятел.",
        tag=TAG_SUPPORT,
        dimensions=(taxonomy.DEPRESSIVE_SYMPTOMS, taxonomy.MENTAL_STATE),
        levels=(taxonomy.LEVEL_HIGH,),
        modes=(MODE_FRIEND,),
        effort=EFFORT_STRETCH,
    ),
    TaskTemplate(
        id="friend-save-a-helpline",
        title="Запиши си телефон за помощ",
        description="За да го имаш подръка, ако някой ден потрябва бързо.",
        tag=TAG_SUPPORT,
        dimensions=(taxonomy.DEPRESSIVE_SYMPTOMS,),
        levels=(taxonomy.LEVEL_HIGH,),
        modes=(MODE_FRIEND,),
        effort=EFFORT_GENTLE,
    ),
    TaskTemplate(
        id="friend-invite-somewhere-else",
        title="Предложи друго място",
        description="Там, където обикновено се събирате, невинаги помага. Предложи алтернатива.",
        tag=TAG_ENVIRONMENT,
        dimensions=(taxonomy.SUBSTANCE_USE_FREQUENCY, taxonomy.SOCIAL_CONTACTS),
        levels=(taxonomy.LEVEL_MODERATE, taxonomy.LEVEL_HIGH),
        modes=(MODE_FRIEND,),
        effort=EFFORT_STEADY,
    ),
    TaskTemplate(
        id="friend-take-care-of-yourself",
        title="Провери и себе си",
        description="Да подкрепяш някого е тежко. Един час този уикенд е за теб.",
        tag=TAG_BODY,
        dimensions=(),
        levels=ALL_LEVELS,
        modes=(MODE_FRIEND,),
        effort=EFFORT_GENTLE,
    ),
    TaskTemplate(
        id="friend-note-what-you-noticed",
        title="Запиши какво забеляза",
        description="Едно нещо, което ти е направило впечатление тази седмица.",
        tag=TAG_REFLECTION,
        dimensions=(),
        levels=(taxonomy.LEVEL_LOW, taxonomy.LEVEL_MODERATE),
        modes=(MODE_FRIEND,),
        effort=EFFORT_GENTLE,
    ),
)
