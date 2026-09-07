"""Reading a few weeks of diary entries back as plain sentences.

A pure function of its inputs. ``analyze_diary`` takes a batch of entries and
returns statements about them. It touches no clock, no database and no network:
the C# backend gathers the entries, sends them, and stores what comes back, and
nothing about the method below depends on when or why it was called.

The method, in full:

1. Fewer than ``MINIMUM_ENTRIES`` entries and nothing is claimed at all. The
   result says ``not_enough_data`` and carries no insights.
2. Otherwise each detector runs over the whole window and returns at most one
   insight: a weekday whose cravings run high, the trigger that keeps coming
   back, the direction mood is moving, and the thing that has been helping.
3. Each insight carries a strength — how far past its threshold it landed — and
   the strongest ``MAXIMUM_INSIGHTS`` are returned, strongest first.

Every threshold is in ``insight_config``, and every detector is written the same
way: measure, compare against one named threshold, and return nothing when it is
not cleared. Returning nothing is a normal outcome and appears on screen as a
diary with no pattern in it yet — which is the truth for most people most of the
time, and a far better thing to show than an invented pattern.

Deterministic: the same entries produce the same statements, and ties break on
something stable — the count, then the word — rather than on dictionary order.
"""

from collections import Counter, defaultdict
from collections.abc import Iterable
from dataclasses import dataclass, field
from datetime import date
from statistics import median

from app import insight_config as tuning


@dataclass(frozen=True)
class DiaryEntry:
    """One diary entry, as the C# backend stores and forwards it.

    Multiple entries may share a date — the schema allows it deliberately, since
    a craving is an event rather than a daily average — so nothing here assumes
    one entry per day.
    """

    entry_date: date
    mood: int
    craving: int
    used_today: bool
    triggers: tuple[str, ...] = ()
    what_helped: tuple[str, ...] = ()


@dataclass(frozen=True)
class Insight:
    """One thing noticed, and one thing to try about it.

    The strategy is not optional. An observation about someone's own worst days,
    handed over with nothing to do about it, is a burden rather than an insight —
    so a detector that cannot suggest anything does not produce a statement.
    """

    kind: str
    statement: str
    strategy: str

    # How far past its threshold this landed, in the units of whatever it
    # measured. Used to rank insights against each other and reported so a
    # surprising statement can be explained from the output alone.
    strength: float

    def as_dict(self) -> dict[str, object]:
        return {
            "kind": self.kind,
            "statement": self.statement,
            "strategy": self.strategy,
            "strength": round(self.strength, 3),
        }


@dataclass(frozen=True)
class DiaryAnalysis:
    status: str
    entry_count: int

    # How many entries the analysis needs. Sent even when the threshold has been
    # met, so the client can say "three more days" without holding its own copy
    # of a number this service owns.
    minimum_entries: int

    insights: list[Insight] = field(default_factory=list)

    def as_dict(self) -> dict[str, object]:
        return {
            "status": self.status,
            "entryCount": self.entry_count,
            "minimumEntries": self.minimum_entries,
            "insights": [insight.as_dict() for insight in self.insights],
        }


def analyze_diary(entries: list[DiaryEntry]) -> DiaryAnalysis:
    """Read a batch of diary entries back as plain-language insights.

    ``entries`` is a trailing window — the backend sends a few weeks. Order does
    not matter: they are sorted by date here, so a caller that sends newest first
    and one that sends oldest first get the same answer.

    Returns ``not_enough_data`` below ``MINIMUM_ENTRIES``, and an empty insight
    list when there were enough entries but no pattern cleared its threshold.
    The two are different facts and are reported differently.
    """
    ordered = _window(entries)

    if len(ordered) < tuning.MINIMUM_ENTRIES:
        return DiaryAnalysis(
            status=tuning.STATUS_NOT_ENOUGH_DATA,
            entry_count=len(ordered),
            minimum_entries=tuning.MINIMUM_ENTRIES,
        )

    found = [
        insight
        for insight in (
            _craving_day(ordered),
            _trigger(ordered),
            _mood_trend(ordered),
            _helped(ordered),
        )
        if insight is not None
    ]

    # Strongest first, and ties broken on the kind's order in the config rather
    # than on the order the detectors happen to be listed in above.
    found.sort(key=lambda insight: (-insight.strength, tuning.KINDS.index(insight.kind)))

    return DiaryAnalysis(
        status=tuning.STATUS_OK,
        entry_count=len(ordered),
        minimum_entries=tuning.MINIMUM_ENTRIES,
        insights=found[: tuning.MAXIMUM_INSIGHTS],
    )


# ---------------------------------------------------------------------------
# The detectors
# ---------------------------------------------------------------------------


def _craving_day(entries: list[DiaryEntry]) -> Insight | None:
    """The weekday whose cravings run highest, if one stands out.

    Two choices here decide whether this detector tells the truth on a short
    diary, and both are deliberate.

    It compares the day against the *other* days rather than against the overall
    average. A day is part of its own overall average, so comparing to it would
    understate every spike — most of all in a short window, which is exactly
    where the claim is shakiest and should be hardest to make.

    And it compares typical days, not averages. A weekday has only three to five
    entries behind it in a month, and a mean over three is moved bodily by one
    bad night: two ordinary Fridays and one terrible one average out to a
    "pattern about Fridays" that is really a fact about one Friday. The median
    says what a Friday is usually like, which is what the sentence claims.
    """
    by_weekday: defaultdict[int, list[int]] = defaultdict(list)

    for entry in entries:
        by_weekday[entry.entry_date.weekday()].append(entry.craving)

    best: tuple[float, int, float, float] | None = None

    for weekday, cravings in sorted(by_weekday.items()):
        if len(cravings) < tuning.MINIMUM_ENTRIES_PER_WEEKDAY:
            # Not enough of that day to say anything about it.
            continue

        others = [entry.craving for entry in entries if entry.entry_date.weekday() != weekday]

        if not others:
            # Every entry falls on one weekday, so there is nothing to stand out
            # from. Possible with a window of exactly a few weeks of Fridays.
            continue

        day_typical = median(cravings)
        other_typical = median(others)
        delta = day_typical - other_typical

        if delta < tuning.CRAVING_SPIKE_DELTA:
            continue

        # Sorted ascending above, so a later weekday only wins on a strictly
        # larger delta — the earlier day in the week breaks a tie.
        if best is None or delta > best[0]:
            best = (delta, weekday, day_typical, other_typical)

    if best is None:
        return None

    delta, weekday, day_typical, other_typical = best
    name = tuning.WEEKDAY_NAMES[weekday]

    return Insight(
        kind=tuning.KIND_CRAVING_DAY,
        statement=tuning.CRAVING_DAY_STATEMENT.format(
            weekday=name, day_typical=day_typical, other_typical=other_typical
        ),
        strategy=tuning.CRAVING_DAY_STRATEGY.format(weekday=name),
        # Points of craving above the rest of the week, past the threshold.
        strength=delta - tuning.CRAVING_SPIKE_DELTA,
    )


def _trigger(entries: list[DiaryEntry]) -> Insight | None:
    """The trigger that keeps coming back, if one is frequent enough."""
    counted = _count_tags(entry.triggers for entry in entries)

    if not counted:
        return None

    tag, count, label = counted[0]
    share = count / len(entries)

    if count < tuning.MINIMUM_TRIGGER_COUNT or share < tuning.MINIMUM_TRIGGER_SHARE:
        return None

    return Insight(
        kind=tuning.KIND_TRIGGER,
        statement=tuning.TRIGGER_STATEMENT.format(trigger=label, count=count, total=len(entries)),
        # A preset tag gets advice written for it; anything a person typed
        # themselves gets the generic line. Making something up for a word we
        # have never seen is the failure mode this whole feature guards against.
        strategy=tuning.TRIGGER_STRATEGIES.get(
            tag, tuning.TRIGGER_STRATEGY_FALLBACK.format(trigger=label)
        ),
        # How much of the window it accounts for, past the threshold.
        strength=share - tuning.MINIMUM_TRIGGER_SHARE,
    )


def _mood_trend(entries: list[DiaryEntry]) -> Insight | None:
    """Which way mood has moved across the window, if it has moved.

    The window is halved by position rather than by date: entries are already in
    date order, and splitting on the midpoint keeps both halves the same size
    even when someone wrote three entries one day and none the next.
    """
    midpoint = len(entries) // 2
    earlier = entries[:midpoint]
    recent = entries[midpoint:]

    if (
        len(earlier) < tuning.MINIMUM_ENTRIES_PER_HALF
        or len(recent) < tuning.MINIMUM_ENTRIES_PER_HALF
    ):
        return None

    earlier_average = sum(entry.mood for entry in earlier) / len(earlier)
    recent_average = sum(entry.mood for entry in recent) / len(recent)
    delta = recent_average - earlier_average

    if abs(delta) < tuning.MOOD_TREND_DELTA:
        return None

    rising = delta > 0

    return Insight(
        kind=tuning.KIND_MOOD_TREND,
        statement=(tuning.MOOD_UP_STATEMENT if rising else tuning.MOOD_DOWN_STATEMENT).format(
            recent=recent_average, earlier=earlier_average
        ),
        strategy=tuning.MOOD_UP_STRATEGY if rising else tuning.MOOD_DOWN_STRATEGY,
        # Points of mood moved, past the threshold.
        strength=abs(delta) - tuning.MOOD_TREND_DELTA,
    )


def _helped(entries: list[DiaryEntry]) -> Insight | None:
    """The thing that has been helping, if anything has more than once."""
    counted = _count_tags(entry.what_helped for entry in entries)

    if not counted:
        return None

    _, count, label = counted[0]

    if count < tuning.MINIMUM_HELPED_COUNT:
        return None

    return Insight(
        kind=tuning.KIND_HELPED,
        statement=tuning.HELPED_STATEMENT.format(helped=label, count=count),
        strategy=tuning.HELPED_STRATEGY,
        # Deliberately the weakest of the four at equal evidence: it is ranked
        # below the problems it sits beside, so a window holding both a spike
        # and a working strategy leads with the spike. Kept in the list though —
        # a diary read back as nothing but bad news is one people stop writing.
        strength=(count - tuning.MINIMUM_HELPED_COUNT) / len(entries),
    )


# ---------------------------------------------------------------------------
# Shared helpers
# ---------------------------------------------------------------------------


def _window(entries: list[DiaryEntry]) -> list[DiaryEntry]:
    """The entries the analysis reads, oldest first.

    Sorted here rather than trusted from the caller, so the halves the mood
    trend compares are actually earlier and later. Sorting is stable, so several
    entries on one day keep the order they arrived in.

    Trimmed to the newest ``MAXIMUM_ENTRIES``: what someone is like now matters
    more than what they were like two months ago, and a caller that sends a year
    of history should not turn one request into a year of work.
    """
    ordered = sorted(entries, key=lambda entry: entry.entry_date)

    return ordered[-tuning.MAXIMUM_ENTRIES :]


def _count_tags(per_entry: Iterable[Iterable[str]]) -> list[tuple[str, int, str]]:
    """Tags by how many entries they appear in, most frequent first.

    Counted case-insensitively, because "Стрес" and "стрес" are the same fact
    about a week — the same rule DiaryTags applies when it deduplicates within
    one entry. The label returned is the spelling the person used most often,
    since the words on the screen should be theirs.

    Counted once per entry: a tag repeated within a single entry cannot happen
    through the client, and if it ever did it would inflate one day into a
    pattern.

    Ties break on the count and then on the tag itself, so two equally common
    triggers always resolve the same way rather than on iteration order.
    """
    counts: Counter[str] = Counter()
    spellings: defaultdict[str, Counter[str]] = defaultdict(Counter)

    for tags in per_entry:
        seen: set[str] = set()

        for tag in tags:
            cleaned = tag.strip()

            if not cleaned:
                continue

            key = cleaned.casefold()
            spellings[key][cleaned] += 1

            if key in seen:
                continue

            seen.add(key)
            counts[key] += 1

    return [
        (key, count, _label(spellings[key]))
        for key, count in sorted(counts.items(), key=lambda pair: (-pair[1], pair[0]))
    ]


def _label(spellings: Counter[str]) -> str:
    """The spelling someone used most often, ties broken alphabetically."""
    return min(spellings.items(), key=lambda pair: (-pair[1], pair[0]))[0]
