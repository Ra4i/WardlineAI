"""The one place diary pattern analysis is tuned.

Every number that decides whether a pattern is reported lives here: how many
entries are needed before anything is claimed at all, how large a difference has
to be before it counts as a spike or a trend, and how many insights a person is
shown at once. ``app/insights.py`` holds the method and no magic numbers, so the
rule behind a statement someone reads about themselves can be read off this file.

The bias this file encodes, stated once so it can be argued with: a fabricated
pattern is far worse than a missed one. Someone opening a recovery app is
already inclined to believe what it tells them about themselves, and "you crave
most on Fridays" said on the strength of two Fridays is not an insight, it is a
suggestion. Every threshold below is therefore set where a pattern would be
visible to a person reading their own diary, not at the edge of statistical
detectability — and when nothing clears the bar, the honest answer is that
nothing was found.
"""

from typing import Final

# ---------------------------------------------------------------------------
# How much diary is enough
# ---------------------------------------------------------------------------

# Fewer entries than this and no pattern is claimed at all — the response says
# so explicitly rather than reporting what a handful of days happened to say.
#
# A week, because that is the shortest span in which a day-of-week pattern can
# even exist. Below it, every "pattern" is a description of individual days.
MINIMUM_ENTRIES: Final[int] = 7

# The most entries one analysis reads. The backend sends a trailing few weeks;
# this is a ceiling on a caller that sends more, so a very long history cannot
# turn one request into an unbounded amount of work.
#
# Newest are kept when there are more: what someone is like now matters more
# than what they were like two months ago.
MAXIMUM_ENTRIES: Final[int] = 200

# ---------------------------------------------------------------------------
# Statuses
# ---------------------------------------------------------------------------

# Enough entries to look at, whether or not anything was found.
STATUS_OK: Final[str] = "ok"

# Fewer than MINIMUM_ENTRIES. Distinct from "looked and found nothing", because
# the two mean opposite things to the person reading them.
STATUS_NOT_ENOUGH_DATA: Final[str] = "not_enough_data"

STATUSES: Final[tuple[str, ...]] = (STATUS_OK, STATUS_NOT_ENOUGH_DATA)

# ---------------------------------------------------------------------------
# The kinds of pattern this service looks for
# ---------------------------------------------------------------------------

# A weekday on which cravings run higher than the rest of the week.
KIND_CRAVING_DAY: Final[str] = "craving_day_spike"

# A trigger tag that keeps coming back.
KIND_TRIGGER: Final[str] = "trigger_frequency"

# Mood moving over the window, in either direction.
KIND_MOOD_TREND: Final[str] = "mood_trend"

# Something the person recorded as helping, more than once. The one insight that
# is about what is working rather than what is going wrong, and the reason it
# exists: a diary read back as nothing but a list of problems is a diary people
# stop writing.
KIND_HELPED: Final[str] = "helped_repeat"

KINDS: Final[tuple[str, ...]] = (
    KIND_CRAVING_DAY,
    KIND_TRIGGER,
    KIND_MOOD_TREND,
    KIND_HELPED,
)

# ---------------------------------------------------------------------------
# Day-of-week craving spikes
# ---------------------------------------------------------------------------

# How many entries a weekday needs before it can be named.
#
# Three, so a claim about Fridays rests on three Fridays. Two would let one bad
# night and one ordinary one define a day of someone's week.
MINIMUM_ENTRIES_PER_WEEKDAY: Final[int] = 3

# How far above the other days' typical craving that day's must run, on the
# 0–10 craving scale.
#
# A point and a half is a difference someone would notice flipping back through
# their own entries. Lower and the app starts naming a day over noise.
#
# Compared as medians rather than averages, because a weekday has only three to
# five entries behind it and a mean over three is moved bodily by one bad night
# — see _craving_day.
CRAVING_SPIKE_DELTA: Final[float] = 1.5

# ---------------------------------------------------------------------------
# Trigger frequency
# ---------------------------------------------------------------------------

# How many times a trigger must appear before it is called a pattern.
MINIMUM_TRIGGER_COUNT: Final[int] = 3

# And what share of entries it must appear in, so a tag used three times in
# sixty entries is not reported as "what keeps setting you off".
MINIMUM_TRIGGER_SHARE: Final[float] = 0.2

# ---------------------------------------------------------------------------
# Mood trends
# ---------------------------------------------------------------------------

# The window is split in half and the halves compared. Each half needs at least
# this many entries for the comparison to mean anything.
MINIMUM_ENTRIES_PER_HALF: Final[int] = 3

# How far the average must move, on the 1–5 mood scale, before it is a trend
# rather than an ordinary fortnight.
MOOD_TREND_DELTA: Final[float] = 0.5

# ---------------------------------------------------------------------------
# What helped
# ---------------------------------------------------------------------------

# How many times something must have helped before it is worth naming back.
#
# Lower than the trigger threshold on purpose. Telling someone the wrong thing
# about what is hurting them is a real harm; telling them a coping strategy
# worked twice when it worked twice is not.
MINIMUM_HELPED_COUNT: Final[int] = 2

# ---------------------------------------------------------------------------
# How many insights a person sees
# ---------------------------------------------------------------------------

# At most this many, strongest first.
#
# Three, because the screen shows a few plain sentences and not a report. A
# person who is handed eight observations about themselves reads none of them.
MAXIMUM_INSIGHTS: Final[int] = 3

# ---------------------------------------------------------------------------
# Wording
# ---------------------------------------------------------------------------

# Bulgarian, like the rest of what the app says — see the C# backend's
# PlanGeneratorService and TaskAdaptationLogic for the same decision and the
# same tone. Plain language, second person, no clinical vocabulary and no
# diagnosis: these sentences are read by the person the diary belongs to,
# about themselves, often on a bad day.

# Weekday names in the "on Fridays" form, indexed the way date.weekday() is:
# Monday is 0.
WEEKDAY_NAMES: Final[tuple[str, ...]] = (
    "понеделник",
    "вторник",
    "сряда",
    "четвъртък",
    "петък",
    "събота",
    "неделя",
)

CRAVING_DAY_STATEMENT: Final[str] = (
    "В {weekday} желанието за употреба е по-силно, отколкото през останалите дни — "
    "обикновено {day_typical:.1f} от 10 срещу {other_typical:.1f}."
)

CRAVING_DAY_STRATEGY: Final[str] = (
    "Планирай {weekday} предварително, докато денят още е далече: уговори се с някого "
    "или запълни вечерта с нещо, което те държи зает."
)

TRIGGER_STATEMENT: Final[str] = (
    "«{trigger}» се появява в {count} от {total} записа — най-честото, което отбелязваш "
    "преди силно желание."
)

# What to try, per trigger. The keys are the preset tags the diary screen offers
# (see DiaryLabels in the client), lowercased.
#
# A preset gets a specific suggestion because the app chose that word and can
# stand behind advice about it. Anything a person typed themselves falls back to
# the generic line below — inventing a coping strategy for a word we have never
# seen is exactly the kind of confident nonsense this feature must not produce.
TRIGGER_STRATEGIES: Final[dict[str, str]] = {
    "стрес": (
        "Когато усетиш, че се натрупва, направи нещо с тялото за десет минути — "
        "разходка, стълби, студена вода. По-лесно е от това да се опиташ да спреш мисълта."
    ),
    "самота": (
        "Напиши на един човек, преди вечерта да е станала тежка. Не е нужно да е "
        "разговор за употребата — стига да не си сам с нея."
    ),
    "скука": (
        "Приготви си предварително какво ще правиш в празните часове. Скуката се "
        "запълва с това, което е под ръка, затова нека е нещо друго."
    ),
    "компания": (
        "Реши преди да тръгнеш докога оставаш и как се прибираш. Решението е "
        "много по-лесно сега, отколкото на място."
    ),
    "конфликт": (
        "След спор дай си половин час, преди да решиш каквото и да е. Кажи на "
        "някого какво се е случило, вместо да го оставиш да се върти."
    ),
    "умора": (
        "Умората прави желанието по-силно. Опитай да си легнеш по-рано в дните, "
        "в които усещаш, че си на изчерпване — това е по-лесната промяна."
    ),
    "пари": (
        "Когато парите са проблемът, планирай предварително седмицата — какво е "
        "нужно и какво може да почака. Тревогата е по-малка, когато е записана."
    ),
    "тъга": (
        "Кажи на един човек как се чувстваш, дори с едно изречение. Тъгата, "
        "останала сама, се превръща в желание за употреба."
    ),
}

TRIGGER_STRATEGY_FALLBACK: Final[str] = (
    "Забележи какво идва точно преди «{trigger}» и опитай да подготвиш отговора си "
    "предварително — планирано е по-лесно, отколкото на момента."
)

MOOD_UP_STATEMENT: Final[str] = (
    "Настроението ти се подобрява — средно {recent:.1f} от 5 през последните дни "
    "срещу {earlier:.1f} по-рано."
)

MOOD_UP_STRATEGY: Final[str] = (
    "Виж кои са дните, в които е било най-добре, и какво е било различно в тях. "
    "Това, което работи за теб, вече е в дневника ти."
)

MOOD_DOWN_STATEMENT: Final[str] = (
    "Настроението ти спада — средно {recent:.1f} от 5 през последните дни "
    "срещу {earlier:.1f} по-рано."
)

MOOD_DOWN_STRATEGY: Final[str] = (
    "Тежък период не значи, че си се върнал в началото. Кажи на един човек как си "
    "и намали за малко това, което искаш от себе си."
)

HELPED_STATEMENT: Final[str] = (
    "«{helped}» ти е помагало {count} пъти — това е стратегията, която работи за теб."
)

HELPED_STRATEGY: Final[str] = (
    "Опитай да я включиш и в дните, в които не ти изглежда нужна. Най-полезна е, "
    "преди желанието да е станало силно."
)
