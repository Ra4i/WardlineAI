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

MINIMUM_DIARY_ENTRIES: Final[int] = 14

MAXIMUM_DIARY_ENTRIES: Final[int] = 200

STATUS_OK: Final[str] = "ok"
STATUS_NOT_ENOUGH_DATA: Final[str] = "not_enough_data"

STATUSES: Final[tuple[str, ...]] = (STATUS_OK, STATUS_NOT_ENOUGH_DATA)

KIND_WEEKDAY_SPIKE: Final[str] = "weekday_spike"

KIND_TRIGGER_CORRELATION: Final[str] = "trigger_correlation"

KIND_EMOTION_CORRELATION: Final[str] = "emotion_correlation"

KIND_COMPLETION_CORRELATION: Final[str] = "completion_correlation"

KINDS: Final[tuple[str, ...]] = (
    KIND_WEEKDAY_SPIKE,
    KIND_TRIGGER_CORRELATION,
    KIND_EMOTION_CORRELATION,
    KIND_COMPLETION_CORRELATION,
)

MINIMUM_ENTRIES_PER_WEEKDAY: Final[int] = 3

WEEKDAY_SPIKE_DELTA: Final[float] = 1.5

MINIMUM_TAG_OCCURRENCES: Final[int] = 3

MINIMUM_TAG_CORRELATION_DELTA: Final[float] = 1.5

MINIMUM_COMPLETION_OCCURRENCES: Final[int] = 3

COMPLETION_CORRELATION_DELTA: Final[float] = 1.5

MAXIMUM_PREDICTIONS: Final[int] = 3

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
