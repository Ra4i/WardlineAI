"""The one place cross-signal risk prediction is tuned.

Every number that decides whether a prediction is made lives here, on the same
principle as the C# backend's DiaryInsightsAnalyzer: ``app/risk_prediction.py`` holds the method and no
magic numbers, so the rule behind a forecast someone reads about themselves can
be read off this file.

The bias is the same one DiaryInsightsAnalyzer's own header states, pushed further. A *prediction*
is a stronger claim than an insight — it says something about days that have
not happened yet, not just about days that have — so the bar here is at least
as high as DiaryInsightsAnalyzer's, and higher where the claim is a correlation across
two different sources rather than a fact about one. ``MINIMUM_DIARY_ENTRIES``
below is double ``DiaryInsightsAnalyzer.MinimumEntries`` for exactly this reason: a
prediction is not owed to someone after a week of diary, only after enough of
one to make a forecast worth the confidence a person will read into it.

This file does not duplicate DiaryInsightsAnalyzer's thresholds by importing them,
even where the shape of a rule matches one over there (the weekday comparison,
in particular). Diary insights and risk prediction are two independently
tunable features that happen to look at some of the same rows; importing a
threshold from one into the other would make changing one silently change
the other.
"""

from typing import Final

# ---------------------------------------------------------------------------
# How much diary is enough
# ---------------------------------------------------------------------------

# Fewer diary entries than this and nothing is predicted at all, no matter how
# much chat or task history came along with them. Diary is the only source
# that carries a craving value, so it is what every rule here measures against
# — chat and task signals add texture to a pattern, they do not by themselves
# establish one to react to.
#
# Two weeks, not DiaryInsightsAnalyzer's one: a forecast is a stronger claim than an
# observation, and a cross-signal correlation drawn from a single week is far
# more likely to be a coincidence than the same claim about one source alone.
MINIMUM_DIARY_ENTRIES: Final[int] = 14

# The most diary entries one prediction reads, for the same reason
# DiaryInsightsAnalyzer caps its own window: a very long history sent by
# mistake should not turn one request into unbounded work, and what someone is
# like now matters more than what they were like months ago.
MAXIMUM_DIARY_ENTRIES: Final[int] = 200

# ---------------------------------------------------------------------------
# Statuses
# ---------------------------------------------------------------------------

STATUS_OK: Final[str] = "ok"
STATUS_NOT_ENOUGH_DATA: Final[str] = "not_enough_data"

STATUSES: Final[tuple[str, ...]] = (STATUS_OK, STATUS_NOT_ENOUGH_DATA)

# ---------------------------------------------------------------------------
# The kinds of prediction this service makes
# ---------------------------------------------------------------------------

# A weekday whose craving runs higher than the person's own overall median.
KIND_WEEKDAY_SPIKE: Final[str] = "weekday_spike"

# A diary trigger that keeps preceding a higher craving than days without it.
KIND_TRIGGER_CORRELATION: Final[str] = "trigger_correlation"

# An emotion tagged in chat that does the same.
KIND_EMOTION_CORRELATION: Final[str] = "emotion_correlation"

# Days a planned task went unfinished doing the same again.
KIND_COMPLETION_CORRELATION: Final[str] = "completion_correlation"

KINDS: Final[tuple[str, ...]] = (
    KIND_WEEKDAY_SPIKE,
    KIND_TRIGGER_CORRELATION,
    KIND_EMOTION_CORRELATION,
    KIND_COMPLETION_CORRELATION,
)

# ---------------------------------------------------------------------------
# Day-of-week craving spikes
# ---------------------------------------------------------------------------

# How many entries a weekday needs before it can be named — three, so a claim
# about Fridays rests on three Fridays rather than one bad night.
MINIMUM_ENTRIES_PER_WEEKDAY: Final[int] = 3

# How far above the person's own overall median craving that weekday's must
# run, on the 0-10 craving scale, before it is named. Compared against the
# person's own median across the whole window — "your own average", as the
# spec asks for — rather than against the other days specifically: a
# forward-looking forecast is a claim about the person, not a comparison
# between two groups of days.
WEEKDAY_SPIKE_DELTA: Final[float] = 1.5

# ---------------------------------------------------------------------------
# Tag correlation — diary triggers and chat emotions alike
# ---------------------------------------------------------------------------
#
# One mechanism serves both sources: a tag (a diary trigger, or an emotion
# voiced in chat) is compared by looking up the diary craving recorded on the
# same days it appeared, against the craving on every other day that has a
# diary reading. The mechanism does not care which source the tag came from —
# see _tag_correlation — only the wording and the per-tag strategy differ.

# How many craving readings a tag's days must contribute before it can be
# named — three, the same bar DiaryInsightsAnalyzer sets for a diary trigger
# to be called a pattern at all.
MINIMUM_TAG_OCCURRENCES: Final[int] = 3

# How far the tagged days' median craving must exceed the other days', on the
# 0-10 scale, before the correlation is named.
MINIMUM_TAG_CORRELATION_DELTA: Final[float] = 1.5

# ---------------------------------------------------------------------------
# Task-completion correlation
# ---------------------------------------------------------------------------

# How many craving readings each side — the missed days and the completed
# days — must contribute before the comparison means anything.
MINIMUM_COMPLETION_OCCURRENCES: Final[int] = 3

COMPLETION_CORRELATION_DELTA: Final[float] = 1.5

# ---------------------------------------------------------------------------
# How many predictions a person sees
# ---------------------------------------------------------------------------

# At most this many, strongest first — the same reasoning as the C# backend's
# DiaryInsightsAnalyzer.MaximumInsights: a person handed several forecasts at
# once reads none of them closely.
MAXIMUM_PREDICTIONS: Final[int] = 3

# ---------------------------------------------------------------------------
# Wording
# ---------------------------------------------------------------------------
#
# Bulgarian, plain language, second person — the same register the C#
# backend's DiaryInsightsAnalyzer uses and for the same reason. Forward-looking
# rather than backward-looking:
# an insight reports what happened, a prediction says what is likely to and
# offers something to do before it does.

WEEKDAY_NAMES: Final[tuple[str, ...]] = (
    "понеделник",
    "вторник",
    "сряда",
    "четвъртък",
    "петък",
    "събота",
    "неделя",
)

WEEKDAY_SPIKE_STATEMENT: Final[str] = (
    "В {weekday} желанието за употреба обикновено е по-силно от твоето средно "
    "ниво — {day_typical:.1f} от 10 срещу {overall_typical:.1f}."
)

WEEKDAY_SPIKE_STRATEGY: Final[str] = (
    "Планирай {weekday} предварително, докато денят още е далече: уговори си "
    "занимание или компания за вечерта, преди желанието да се появи."
)

TRIGGER_CORRELATION_STATEMENT: Final[str] = (
    "След «{trigger}» желанието обикновено се покачва — {tag_typical:.1f} от 10 "
    "срещу {other_typical:.1f} в дните без него."
)

# Per-trigger strategies, keyed the same way the C# backend's
# DiaryInsightsAnalyzer keys its own trigger strategies: the lowercased preset
# tags the diary screen offers. Phrased before the
# fact rather than after it, since this is a prediction rather than a
# reflection — the point is to have a plan ready the next time the trigger
# shows up, not to process the last time it did.
TRIGGER_CORRELATION_STRATEGIES: Final[dict[str, str]] = {
    "стрес": (
        "Следващия път, когато усетиш стреса да се натрупва, имай готов план за "
        "десет минути движение — разходка, стълби, студена вода — преди да "
        "решиш каквото и да е друго."
    ),
    "самота": (
        "Реши предварително на кого ще пишеш, когато усетиш самотата — не е "
        "нужно да е разговор за употребата, стига да не си сам с нея."
    ),
    "скука": (
        "Дръж готов кратък списък какво да правиш в празните часове, за да не "
        "решаваш на момента — скуката се запълва с каквото е под ръка."
    ),
    "компания": (
        "Преди да тръгнеш, реши докога оставаш и как се прибираш — решението е "
        "много по-лесно предварително, отколкото на място."
    ),
    "конфликт": (
        "Ако очакваш труден разговор, реши предварително какво ще правиш веднага "
        "след него — обаждане на някого или кратка разходка, преди да вземеш "
        "каквото и да е решение."
    ),
    "умора": (
        "В дните, в които усещаш, че си на изчерпване, планирай да си легнеш "
        "по-рано — умората прави желанието по-силно, и това е по-лесната промяна."
    ),
    "пари": (
        "Когато очакваш финансова седмица да е трудна, планирай я предварително "
        "— какво е нужно и какво може да почака."
    ),
    "тъга": (
        "Реши предварително на кого ще кажеш как се чувстваш — с едно изречение "
        "е достатъчно. Тъгата, останала сама, се превръща в желание за употреба."
    ),
}

TRIGGER_CORRELATION_STRATEGY_FALLBACK: Final[str] = (
    "Забележи кога се появява «{trigger}» и подготви предварително какво ще "
    "направиш вместо употреба — планирано е по-лесно, отколкото на момента."
)

EMOTION_CORRELATION_STATEMENT: Final[str] = (
    "В дните, в които споделяш «{emotion}» в чата, желанието обикновено е "
    "по-силно — {tag_typical:.1f} от 10 срещу {other_typical:.1f} в останалите "
    "дни."
)

# One strategy for every emotion tag rather than a dict keyed by tag, unlike
# the trigger correlation above. The chat emotion taxonomy is its own feature
# (TASK-019) and this service has no curated advice for a tag it has never
# been told the meaning of — writing one per tag now would mean guessing at a
# vocabulary that does not exist yet.
EMOTION_CORRELATION_STRATEGY: Final[str] = (
    "Когато забележиш това усещане, направи нещо конкретно за него същия ден — "
    "обаждане, кратка разходка или дума на глас — вместо да го оставиш да се "
    "натрупва."
)

COMPLETION_CORRELATION_STATEMENT: Final[str] = (
    "В дните, в които не довършваш планираните задачи, желанието обикновено е "
    "по-силно — {missed_typical:.1f} от 10 срещу {completed_typical:.1f}, когато "
    "довършваш поне една."
)

COMPLETION_CORRELATION_STRATEGY: Final[str] = (
    "В натоварен ден довърши поне една малка задача от плана си, дори съкратена "
    "— самото довършване пренасочва вниманието, преди желанието да е станало "
    "силно."
)
