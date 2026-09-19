"""Reading diary, chat and task-completion history back as short forecasts.

A pure function of its inputs, on the same terms as the C# backend's
DiaryInsightsAnalyzer.Analyze: ``predict_risk`` takes three trailing windows
and returns forward-looking
statements about them. It touches no clock, no database and no network — the
C# backend gathers a person's diary, the emotion tag beside each chat turn,
and which tasks they completed, sends a trailing window of each on a nightly
schedule, and stores whatever comes back. This module never sees who was
asked or when.

The method:

1. Diary is the only source that carries a craving value, so nothing can be
   predicted without it. Fewer than ``MINIMUM_DIARY_ENTRIES`` diary rows and
   the result is ``not_enough_data`` regardless of how much chat or task
   history came along — texture from another source does not by itself
   establish a pattern to react to.
2. Otherwise four independent detectors run over the whole window, each
   comparing craving on a group of days against craving on the rest of the
   window, and each returns at most one prediction: a weekday that runs high
   against the person's own median, a diary trigger that keeps preceding a
   higher craving, an emotion voiced in chat that does the same, and days a
   planned task went unfinished doing the same again.
3. Each prediction carries a strength — how far past its threshold it
   landed — and the strongest ``MAXIMUM_PREDICTIONS`` are returned, strongest
   first, exactly as DiaryInsightsAnalyzer.Analyze ranks its insights.

Every threshold is in ``risk_prediction_config``; this file contains the
method and no magic numbers. Returning nothing is a normal outcome, the same
as it is for diary insights: a forecast invented to fill the screen is a far
worse failure than admitting nothing stood out yet.

Deterministic: the same three windows produce the same forecasts, and ties
break on something stable — the correlation's own strength, then the kind's
order in the config — rather than on dictionary or list order.
"""

from collections import Counter, defaultdict
from dataclasses import dataclass, field
from datetime import date
from statistics import median

from app import risk_prediction_config as tuning


@dataclass(frozen=True)
class DiarySignal:
    """One diary entry's contribution to a risk forecast.

    Deliberately thinner than ``insights.DiaryEntry``: mood, whether the day
    was used, and what helped play no part in a prediction, so they are not
    asked for here. Multiple signals may share a date, the same as a diary
    entry may.
    """

    entry_date: date
    craving: int
    triggers: tuple[str, ...] = ()


@dataclass(frozen=True)
class ChatSignal:
    """One chat turn's emotion tag, on the day it was sent.

    The tag is whatever the C# backend's trained classifier (TASK-034,
    ``app/emotion_classifier.py``) made of that turn — chat itself moved to
    the backend, calling an LLM provider directly, once TASK-018/019/020
    retired this service's POST /chat. This module reads whatever string
    arrives; it has no fixed vocabulary of its own.
    """

    entry_date: date
    emotion_tag: str


@dataclass(frozen=True)
class TaskSignal:
    """Whether one planned task was completed, on the day it was due."""

    entry_date: date
    completed: bool


@dataclass(frozen=True)
class Prediction:
    """One forecast, and one concrete thing to try before it comes true.

    The strategy is not optional, on the same principle as ``insights.Insight``:
    a forecast about someone's worst days, handed over with nothing to do
    about it, is a burden rather than a prediction.
    """

    kind: str
    statement: str
    strategy: str

    # How far past its threshold this landed, in craving points. Used to rank
    # predictions against each other and reported so a surprising forecast can
    # be explained from the output alone.
    strength: float

    def as_dict(self) -> dict[str, object]:
        return {
            "kind": self.kind,
            "statement": self.statement,
            "strategy": self.strategy,
            "strength": round(self.strength, 3),
        }


@dataclass(frozen=True)
class RiskPrediction:
    status: str
    entry_count: int

    # How many diary entries the forecast needs. Sent even when the threshold
    # has been met, so the client can say how much more is needed without
    # holding its own copy of a number this service owns.
    minimum_entries: int

    predictions: list[Prediction] = field(default_factory=list)

    def as_dict(self) -> dict[str, object]:
        return {
            "status": self.status,
            "entryCount": self.entry_count,
            "minimumEntries": self.minimum_entries,
            "predictions": [prediction.as_dict() for prediction in self.predictions],
        }


def predict_risk(
    diary: list[DiarySignal],
    chat: list[ChatSignal] | None = None,
    tasks: list[TaskSignal] | None = None,
) -> RiskPrediction:
    """Read three trailing windows back as short, actionable forecasts.

    ``diary`` gates the whole result: it is the only source with a craving
    value, so a bundle with plenty of chat and task history but too little
    diary still comes back as ``not_enough_data``. ``chat`` and ``tasks``
    default to empty, so a caller with nothing from either source still gets
    whatever the diary alone can support.
    """
    chat = chat or []
    tasks = tasks or []

    ordered_diary = sorted(diary, key=lambda entry: entry.entry_date)
    ordered_diary = ordered_diary[-tuning.MAXIMUM_DIARY_ENTRIES :]

    if len(ordered_diary) < tuning.MINIMUM_DIARY_ENTRIES:
        return RiskPrediction(
            status=tuning.STATUS_NOT_ENOUGH_DATA,
            entry_count=len(ordered_diary),
            minimum_entries=tuning.MINIMUM_DIARY_ENTRIES,
        )

    craving_by_date: defaultdict[date, list[int]] = defaultdict(list)

    for entry in ordered_diary:
        craving_by_date[entry.entry_date].append(entry.craving)

    found = [
        prediction
        for prediction in (
            _weekday_spike(ordered_diary),
            _trigger_correlation(ordered_diary, craving_by_date),
            _emotion_correlation(chat, craving_by_date),
            _completion_correlation(tasks, craving_by_date),
        )
        if prediction is not None
    ]

    # Strongest first, ties broken on the kind's order in the config rather
    # than on the order the detectors happen to be listed in above.
    found.sort(key=lambda prediction: (-prediction.strength, tuning.KINDS.index(prediction.kind)))

    return RiskPrediction(
        status=tuning.STATUS_OK,
        entry_count=len(ordered_diary),
        minimum_entries=tuning.MINIMUM_DIARY_ENTRIES,
        predictions=found[: tuning.MAXIMUM_PREDICTIONS],
    )


# ---------------------------------------------------------------------------
# The detectors
# ---------------------------------------------------------------------------


def _weekday_spike(entries: list[DiarySignal]) -> Prediction | None:
    """The weekday whose craving runs highest against the person's own median.

    Compared against the person's own overall median rather than against the
    other days specifically — see risk_prediction_config for why: a forecast
    is a claim about the person, "your own average", not a comparison between
    two groups of days the way DiaryInsightsAnalyzer's backward-looking
    version reads.
    """
    by_weekday: defaultdict[int, list[int]] = defaultdict(list)

    for entry in entries:
        by_weekday[entry.entry_date.weekday()].append(entry.craving)

    overall_typical = median(entry.craving for entry in entries)

    best: tuple[float, int, float] | None = None

    for weekday, cravings in sorted(by_weekday.items()):
        if len(cravings) < tuning.MINIMUM_ENTRIES_PER_WEEKDAY:
            continue

        day_typical = median(cravings)
        delta = day_typical - overall_typical

        if delta < tuning.WEEKDAY_SPIKE_DELTA:
            continue

        # Sorted ascending above, so a later weekday only wins on a strictly
        # larger delta — the earlier day in the week breaks a tie.
        if best is None or delta > best[0]:
            best = (delta, weekday, day_typical)

    if best is None:
        return None

    delta, weekday, day_typical = best
    name = tuning.WEEKDAY_NAMES[weekday]

    return Prediction(
        kind=tuning.KIND_WEEKDAY_SPIKE,
        statement=tuning.WEEKDAY_SPIKE_STATEMENT.format(
            weekday=name, day_typical=day_typical, overall_typical=overall_typical
        ),
        strategy=tuning.WEEKDAY_SPIKE_STRATEGY.format(weekday=name),
        strength=delta - tuning.WEEKDAY_SPIKE_DELTA,
    )


def _trigger_correlation(
    entries: list[DiarySignal], craving_by_date: dict[date, list[int]]
) -> Prediction | None:
    """The diary trigger whose days ran higher than the rest, if one stands out."""
    winner = _tag_correlation(_tag_dates_from_diary(entries), craving_by_date)

    if winner is None:
        return None

    delta, tag_key, label, tag_typical, other_typical = winner

    return Prediction(
        kind=tuning.KIND_TRIGGER_CORRELATION,
        statement=tuning.TRIGGER_CORRELATION_STATEMENT.format(
            trigger=label, tag_typical=tag_typical, other_typical=other_typical
        ),
        # A preset tag gets advice written for it; anything a person typed
        # themselves gets the generic line — see risk_prediction_config.
        strategy=tuning.TRIGGER_CORRELATION_STRATEGIES.get(
            tag_key, tuning.TRIGGER_CORRELATION_STRATEGY_FALLBACK.format(trigger=label)
        ),
        strength=delta - tuning.MINIMUM_TAG_CORRELATION_DELTA,
    )


def _emotion_correlation(
    chat: list[ChatSignal], craving_by_date: dict[date, list[int]]
) -> Prediction | None:
    """The chat emotion whose days ran higher than the rest, if one stands out."""
    winner = _tag_correlation(_tag_dates_from_chat(chat), craving_by_date)

    if winner is None:
        return None

    delta, _tag_key, label, tag_typical, other_typical = winner

    return Prediction(
        kind=tuning.KIND_EMOTION_CORRELATION,
        statement=tuning.EMOTION_CORRELATION_STATEMENT.format(
            emotion=label, tag_typical=tag_typical, other_typical=other_typical
        ),
        strategy=tuning.EMOTION_CORRELATION_STRATEGY,
        strength=delta - tuning.MINIMUM_TAG_CORRELATION_DELTA,
    )


def _completion_correlation(
    tasks: list[TaskSignal], craving_by_date: dict[date, list[int]]
) -> Prediction | None:
    """Whether craving runs higher on days a planned task went unfinished.

    A day counts as "missed" only if every task due that day went
    unfinished — one completed task among several is enough to call the day a
    completed one. Days with no diary reading contribute to neither group:
    there is no craving to compare on a day nobody wrote about.
    """
    completions_by_date: defaultdict[date, list[bool]] = defaultdict(list)

    for task in tasks:
        completions_by_date[task.entry_date].append(task.completed)

    missed_dates = {day for day, done in completions_by_date.items() if not any(done)}
    completed_dates = {day for day, done in completions_by_date.items() if any(done)}

    missed = [craving for day in missed_dates for craving in craving_by_date.get(day, [])]
    completed = [craving for day in completed_dates for craving in craving_by_date.get(day, [])]

    if (
        len(missed) < tuning.MINIMUM_COMPLETION_OCCURRENCES
        or len(completed) < tuning.MINIMUM_COMPLETION_OCCURRENCES
    ):
        return None

    missed_typical = median(missed)
    completed_typical = median(completed)
    delta = missed_typical - completed_typical

    if delta < tuning.COMPLETION_CORRELATION_DELTA:
        return None

    return Prediction(
        kind=tuning.KIND_COMPLETION_CORRELATION,
        statement=tuning.COMPLETION_CORRELATION_STATEMENT.format(
            missed_typical=missed_typical, completed_typical=completed_typical
        ),
        strategy=tuning.COMPLETION_CORRELATION_STRATEGY,
        strength=delta - tuning.COMPLETION_CORRELATION_DELTA,
    )


# ---------------------------------------------------------------------------
# Shared helpers
# ---------------------------------------------------------------------------


def _tag_correlation(
    tag_dates: dict[str, tuple[set[date], str]],
    craving_by_date: dict[date, list[int]],
) -> tuple[float, str, str, float, float] | None:
    """The strongest tag whose days ran higher than the rest, if one clears the bar.

    One mechanism for both diary triggers and chat emotions: a tag's days are
    looked up in the diary's own craving-by-date map, and compared against
    every other day that has a diary reading. Which source the tag came from
    makes no difference here — only the caller's wording does.

    Returns ``(delta, tag_key, label, tag_typical, other_typical)`` for the
    strongest correlation that clears both thresholds, or ``None``.
    """
    best: tuple[float, str, str, float, float] | None = None

    for tag_key, (dates, label) in sorted(tag_dates.items()):
        tagged = [craving for day in dates for craving in craving_by_date.get(day, [])]

        if len(tagged) < tuning.MINIMUM_TAG_OCCURRENCES:
            continue

        other = [
            craving
            for day, cravings in craving_by_date.items()
            if day not in dates
            for craving in cravings
        ]

        if not other:
            # Every diary reading falls on a day this tag also touched, so
            # there is nothing to stand out from.
            continue

        tag_typical = median(tagged)
        other_typical = median(other)
        delta = tag_typical - other_typical

        if delta < tuning.MINIMUM_TAG_CORRELATION_DELTA:
            continue

        # Sorted by tag_key ascending above, so a later tag only wins on a
        # strictly larger delta — ties resolve to the same tag on every run.
        if best is None or delta > best[0]:
            best = (delta, tag_key, label, tag_typical, other_typical)

    return best


def _tag_dates_from_diary(entries: list[DiarySignal]) -> dict[str, tuple[set[date], str]]:
    """Diary trigger tags, and every date each one appeared on."""
    dates_by_key: defaultdict[str, set[date]] = defaultdict(set)
    spellings: defaultdict[str, Counter[str]] = defaultdict(Counter)

    for entry in entries:
        for tag in entry.triggers:
            _record_tag(tag, entry.entry_date, dates_by_key, spellings)

    return {key: (dates, _label(spellings[key])) for key, dates in dates_by_key.items()}


def _tag_dates_from_chat(signals: list[ChatSignal]) -> dict[str, tuple[set[date], str]]:
    """Chat emotion tags, and every date each one was sent on."""
    dates_by_key: defaultdict[str, set[date]] = defaultdict(set)
    spellings: defaultdict[str, Counter[str]] = defaultdict(Counter)

    for signal in signals:
        _record_tag(signal.emotion_tag, signal.entry_date, dates_by_key, spellings)

    return {key: (dates, _label(spellings[key])) for key, dates in dates_by_key.items()}


def _record_tag(
    tag: str,
    entry_date: date,
    dates_by_key: defaultdict[str, set[date]],
    spellings: defaultdict[str, Counter[str]],
) -> None:
    """Files one tag under its casefolded key, tracking dates and spellings.

    Counted case-insensitively, the same rule ``insights._count_tags`` applies:
    "Стрес" and "стрес" are the same fact about a day. The label kept is
    whichever spelling was used most often, since the words on the screen
    should be the person's own.
    """
    cleaned = tag.strip()

    if not cleaned:
        return

    key = cleaned.casefold()
    dates_by_key[key].add(entry_date)
    spellings[key][cleaned] += 1


def _label(spellings: Counter[str]) -> str:
    """The spelling someone used most often, ties broken alphabetically."""
    return min(spellings.items(), key=lambda pair: (-pair[1], pair[0]))[0]
