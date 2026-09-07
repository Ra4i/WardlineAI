"""The diary analysis method itself, without the endpoint in the way.

Two things get most of the attention here, because they are what this feature
lives or dies on.

A pattern that is really there must be found: the Friday history below is the
one the task names, and it is built the way a real diary would look rather than
as a pair of numbers chosen to clear a threshold.

And a pattern that is not there must not be reported. Half of these tests exist
to prove the detectors stay quiet — on a short history, on a flat one, on a tag
that appeared twice. A recovery app that tells someone a confident, invented
fact about their own worst days does more harm than one that says nothing.
"""

import math
from datetime import date, timedelta

from app import insight_config as tuning
from app.insights import DiaryEntry, analyze_diary

# A Monday, so weekday arithmetic below reads the way it is written.
START = date(2026, 3, 2)


def entry(
    day: int,
    mood: int = 3,
    craving: int = 3,
    used: bool = False,
    triggers: tuple[str, ...] = (),
    helped: tuple[str, ...] = (),
) -> DiaryEntry:
    """One entry, ``day`` days after START."""
    return DiaryEntry(
        entry_date=START + timedelta(days=day),
        mood=mood,
        craving=craving,
        used_today=used,
        triggers=triggers,
        what_helped=helped,
    )


def three_weeks(**overrides: object) -> list[DiaryEntry]:
    """Twenty-one ordinary days, one entry each, with nothing to find in them."""
    return [entry(day, **overrides) for day in range(21)]  # type: ignore[arg-type]


def kinds(entries: list[DiaryEntry]) -> list[str]:
    return [insight.kind for insight in analyze_diary(entries).insights]


def only(entries: list[DiaryEntry], kind: str):
    """The one insight of that kind, or a failed assertion saying so."""
    found = [insight for insight in analyze_diary(entries).insights if insight.kind == kind]

    assert len(found) == 1, f"expected exactly one {kind}, got {kinds(entries)}"

    return found[0]


# ---- Not enough data --------------------------------------------------------


def test_an_empty_diary_is_not_enough_data():
    analysis = analyze_diary([])

    assert analysis.status == tuning.STATUS_NOT_ENOUGH_DATA
    assert analysis.entry_count == 0
    assert analysis.insights == []


# The boundary, from both sides. One entry short must say so, and the first
# entry that reaches the threshold must switch the answer over.
def test_one_entry_short_of_the_minimum_is_not_enough_data():
    entries = [entry(day) for day in range(tuning.MINIMUM_ENTRIES - 1)]

    assert analyze_diary(entries).status == tuning.STATUS_NOT_ENOUGH_DATA


def test_the_minimum_number_of_entries_is_enough_to_look():
    entries = [entry(day) for day in range(tuning.MINIMUM_ENTRIES)]

    assert analyze_diary(entries).status == tuning.STATUS_OK


# A short diary must never produce a statement, however striking it looks. This
# is the whole of "never fabricate a pattern": three towering Fridays in a
# five-entry diary are three bad days, not a pattern about Fridays.
def test_a_short_diary_yields_no_insights_however_striking_it_looks():
    entries = [
        entry(0, craving=10, triggers=("стрес",), helped=("разходка",)),
        entry(4, craving=10, triggers=("стрес",), helped=("разходка",)),
        entry(11, craving=10, triggers=("стрес",), helped=("разходка",)),
        entry(18, craving=10, triggers=("стрес",), helped=("разходка",)),
    ]

    analysis = analyze_diary(entries)

    assert analysis.status == tuning.STATUS_NOT_ENOUGH_DATA
    assert analysis.insights == []


# The minimum is reported either way, so the client can say how much is left
# without holding its own copy of a number this service owns.
def test_the_minimum_is_reported_whether_or_not_it_was_met():
    assert analyze_diary([]).minimum_entries == tuning.MINIMUM_ENTRIES
    assert analyze_diary(three_weeks()).minimum_entries == tuning.MINIMUM_ENTRIES


# ---- The pattern the task names: elevated Friday craving --------------------


def friday_history() -> list[DiaryEntry]:
    """Three weeks in which Fridays are noticeably worse than the rest.

    Not flat otherwise: the other days vary between 2 and 4, so the detector has
    to find the day rather than the one number that is different.
    """
    ordinary = {0: 3, 1: 2, 2: 3, 3: 4, 5: 3, 6: 2}

    return [
        entry(
            day,
            craving=8
            if (START + timedelta(days=day)).weekday() == 4
            else ordinary[(START + timedelta(days=day)).weekday()],
        )
        for day in range(21)
    ]


def test_an_elevated_friday_craving_is_detected():
    insight = only(friday_history(), tuning.KIND_CRAVING_DAY)

    assert "петък" in insight.statement

    # The statement carries the numbers behind it, so someone can check the
    # claim against their own diary rather than take it on trust.
    assert "8.0" in insight.statement
    assert insight.strategy


def test_a_flat_week_names_no_day():
    assert tuning.KIND_CRAVING_DAY not in kinds(three_weeks(craving=5))


# One terrible Friday among ordinary ones is a bad night, not a fact about
# Fridays — and this is the case a mean would get wrong, since one 10 drags the
# average of three days over the threshold on its own.
def test_a_single_bad_day_does_not_become_a_weekday_pattern():
    entries = three_weeks(craving=2)
    entries[4] = entry(4, craving=10)

    assert tuning.KIND_CRAVING_DAY not in kinds(entries)


# Fewer than MINIMUM_ENTRIES_PER_WEEKDAY of a day and it cannot be named at all,
# however bad every one of them was.
def test_a_weekday_seen_twice_is_not_named():
    entries = [
        entry(day, craving=10 if (START + timedelta(days=day)).weekday() == 4 else 2)
        for day in range(14)
    ]

    assert tuning.KIND_CRAVING_DAY not in kinds(entries)


# Just under the threshold stays quiet, at it the day is named. Written against
# the configured delta rather than a hardcoded number, so retuning the config
# retunes the test with it — and in whole points, because the craving scale is
# whole points and a diary cannot record 3.5.
def test_the_craving_spike_threshold_is_respected():
    def with_fridays_at(craving: int) -> list[DiaryEntry]:
        return [
            entry(day, craving=craving if (START + timedelta(days=day)).weekday() == 4 else 2)
            for day in range(21)
        ]

    # Every other day sits at 2, so a Friday at the first whole point that
    # clears the delta is a spike and the point below it is not.
    clears = math.ceil(2 + tuning.CRAVING_SPIKE_DELTA)

    assert tuning.KIND_CRAVING_DAY not in kinds(with_fridays_at(clears - 1))
    assert tuning.KIND_CRAVING_DAY in kinds(with_fridays_at(clears))


# ---- Trigger frequency ------------------------------------------------------


def test_a_recurring_trigger_is_named_with_a_strategy():
    entries = three_weeks()

    for day in (0, 3, 7, 12, 18):
        entries[day] = entry(day, triggers=("стрес",))

    insight = only(entries, tuning.KIND_TRIGGER)

    assert "стрес" in insight.statement
    assert "5" in insight.statement

    # A preset tag gets the advice written for it, not the generic line.
    assert insight.strategy == tuning.TRIGGER_STRATEGIES["стрес"]


# A tag nobody wrote a strategy for still gets one — a generic one that names
# the tag rather than an invented specific.
def test_a_users_own_trigger_word_gets_the_generic_strategy():
    entries = three_weeks()

    for day in (0, 5, 9, 14, 20):
        entries[day] = entry(day, triggers=("мачовете в събота",))

    insight = only(entries, tuning.KIND_TRIGGER)

    assert "мачовете в събота" in insight.statement
    assert insight.strategy == tuning.TRIGGER_STRATEGY_FALLBACK.format(trigger="мачовете в събота")


def test_a_trigger_seen_twice_is_not_a_pattern():
    entries = three_weeks()
    entries[2] = entry(2, triggers=("скука",))
    entries[9] = entry(9, triggers=("скука",))

    assert tuning.KIND_TRIGGER not in kinds(entries)


# Three mentions in sixty entries is not "what keeps setting you off", even
# though three clears the count on its own.
def test_a_rare_trigger_in_a_long_diary_is_not_a_pattern():
    entries = [entry(day) for day in range(60)]

    for day in (1, 20, 40):
        entries[day] = entry(day, triggers=("пари",))

    assert tuning.KIND_TRIGGER not in kinds(entries)


# "Стрес" and "стрес" are the same fact about a fortnight, and the spelling the
# person used most often is the one that comes back.
def test_trigger_counting_ignores_case_and_keeps_the_common_spelling():
    entries = three_weeks()

    for day, tag in ((0, "Стрес"), (4, "стрес"), (8, "стрес"), (13, "СТРЕС"), (17, "стрес")):
        entries[day] = entry(day, triggers=(tag,))

    insight = only(entries, tuning.KIND_TRIGGER)

    # Counted as one tag, and reported in the spelling used most often — the
    # words on the screen should be the person's own.
    assert "«стрес»" in insight.statement
    assert "5" in insight.statement


# ---- Mood trends ------------------------------------------------------------


def test_a_rising_mood_is_reported_as_rising():
    entries = [entry(day, mood=2 if day < 10 else 4) for day in range(20)]

    insight = only(entries, tuning.KIND_MOOD_TREND)

    assert insight.statement == tuning.MOOD_UP_STATEMENT.format(recent=4.0, earlier=2.0)
    assert insight.strategy == tuning.MOOD_UP_STRATEGY


def test_a_falling_mood_is_reported_as_falling():
    entries = [entry(day, mood=4 if day < 10 else 2) for day in range(20)]

    insight = only(entries, tuning.KIND_MOOD_TREND)

    assert insight.statement == tuning.MOOD_DOWN_STATEMENT.format(recent=2.0, earlier=4.0)
    assert insight.strategy == tuning.MOOD_DOWN_STRATEGY


def test_a_steady_mood_is_not_a_trend():
    assert tuning.KIND_MOOD_TREND not in kinds(three_weeks(mood=3))


# A fortnight that wobbles by a third of a point is an ordinary fortnight.
def test_a_small_mood_movement_is_not_a_trend():
    entries = [entry(day, mood=3 if day < 10 else 4) for day in range(20)]
    entries += [entry(20 + day, mood=3) for day in range(6)]

    assert tuning.KIND_MOOD_TREND not in kinds(entries)


# ---- What helped ------------------------------------------------------------


def test_something_that_helped_more_than_once_is_named_back():
    entries = three_weeks()
    entries[3] = entry(3, helped=("разходка",))
    entries[10] = entry(10, helped=("разходка",))

    insight = only(entries, tuning.KIND_HELPED)

    assert "разходка" in insight.statement
    assert insight.strategy == tuning.HELPED_STRATEGY


def test_something_that_helped_once_is_not_yet_a_strategy():
    entries = three_weeks()
    entries[3] = entry(3, helped=("музика",))

    assert tuning.KIND_HELPED not in kinds(entries)


# ---- Ranking and volume -----------------------------------------------------


# The screen shows a few sentences, not a report.
def test_at_most_three_insights_come_back():
    entries = friday_history()

    entries = [
        DiaryEntry(
            entry_date=row.entry_date,
            mood=2 if index < 10 else 5,
            craving=row.craving,
            used_today=False,
            triggers=("стрес",) if index % 2 == 0 else (),
            what_helped=("разходка",) if index % 3 == 0 else (),
        )
        for index, row in enumerate(entries)
    ]

    analysis = analyze_diary(entries)

    assert len(analysis.insights) == tuning.MAXIMUM_INSIGHTS
    assert analysis.status == tuning.STATUS_OK


# The problems lead. Someone opening the screen should meet the thing worth
# acting on before the encouragement.
def test_a_problem_outranks_the_thing_that_is_working():
    entries = [
        DiaryEntry(
            entry_date=row.entry_date,
            mood=3,
            craving=row.craving,
            used_today=False,
            triggers=(),
            what_helped=("разходка",),
        )
        for row in friday_history()
    ]

    ordered = kinds(entries)

    assert ordered.index(tuning.KIND_CRAVING_DAY) < ordered.index(tuning.KIND_HELPED)


# ---- Properties the method promises -----------------------------------------


# The backend gathers entries newest first; a caller that forwards them in that
# order must get the same answer as one that reverses them.
def test_the_order_entries_arrive_in_does_not_change_the_answer():
    entries = friday_history()

    assert analyze_diary(entries).as_dict() == analyze_diary(list(reversed(entries))).as_dict()


def test_the_same_diary_analyses_the_same_way_twice():
    entries = friday_history()

    assert analyze_diary(entries).as_dict() == analyze_diary(entries).as_dict()


# Multiple entries a day are allowed by the schema deliberately — a craving is
# an event, not a daily average — so nothing may assume one entry per day.
def test_several_entries_on_one_day_are_handled():
    entries = three_weeks() + [entry(20, craving=9), entry(20, craving=1)]

    analysis = analyze_diary(entries)

    assert analysis.status == tuning.STATUS_OK
    assert analysis.entry_count == 23


# A very long history is trimmed rather than refused, and the newest end is what
# survives: what someone is like now matters more than what they were like in
# the spring.
def test_a_very_long_history_is_trimmed_to_the_newest_entries():
    entries = [entry(day, mood=1) for day in range(400)]

    assert analyze_diary(entries).entry_count == tuning.MAXIMUM_ENTRIES


# Every insight carries something to do about it. An observation about someone's
# worst days with nothing attached is a burden rather than an insight.
def test_every_insight_carries_a_strategy():
    for insight in analyze_diary(friday_history()).insights:
        assert insight.statement.strip()
        assert insight.strategy.strip()
        assert insight.kind in tuning.KINDS
