"""``predict_risk`` against synthetic multi-week histories.

What a given bundle of diary, chat and task history yields is proved here,
against the pure function itself — the same split ``test_insights.py`` keeps
with ``analyze_diary``. The wire contract around it — field names, aliases,
that a bundle too thin to forecast from comes back as a result rather than an
error — is tested separately in ``test_predict_risk_endpoint.py``.
"""

from datetime import date, timedelta

from app import risk_prediction_config as tuning
from app.risk_prediction import ChatSignal, DiarySignal, TaskSignal, predict_risk

# A Monday, so weekday arithmetic reads the way it is written.
START = date(2026, 3, 2)


def _diary(day: int, craving: int, *triggers: str) -> DiarySignal:
    return DiarySignal(entry_date=START + timedelta(days=day), craving=craving, triggers=triggers)


def _chat(day: int, emotion_tag: str) -> ChatSignal:
    return ChatSignal(entry_date=START + timedelta(days=day), emotion_tag=emotion_tag)


def _task(day: int, completed: bool) -> TaskSignal:
    return TaskSignal(entry_date=START + timedelta(days=day), completed=completed)


def _is_friday(day: int) -> bool:
    return (START + timedelta(days=day)).weekday() == 4


# A quarter of the days, spread evenly across all seven weekdays so that
# tagging them never accidentally makes one weekday's median stand out —
# see the modules this feeds for the arithmetic. Used by every test below
# that wants exactly one signal to correlate, with no weekday spike riding
# along uninvited.
_SPREAD_DAYS = range(0, 21, 3)


def test_a_fresh_diary_is_not_enough_data():
    result = predict_risk(diary=[])

    assert result.status == tuning.STATUS_NOT_ENOUGH_DATA
    assert result.entry_count == 0
    assert result.minimum_entries == tuning.MINIMUM_DIARY_ENTRIES
    assert result.predictions == []


# The hard gate this feature rests on: diary is the only source with a
# craving value, so no amount of chat or task history compensates for one
# that is too thin to forecast from.
def test_rich_chat_and_tasks_do_not_offset_a_thin_diary():
    diary = [_diary(day, craving=8 if _is_friday(day) else 2) for day in range(10)]
    chat = [_chat(day, "тревожност") for day in range(30)]
    tasks = [_task(day, completed=False) for day in range(30)]

    result = predict_risk(diary=diary, chat=chat, tasks=tasks)

    assert result.status == tuning.STATUS_NOT_ENOUGH_DATA
    assert result.entry_count == 10
    assert result.predictions == []


# The task's verification case: three weeks in which Fridays run high and
# carry a "конфликт" (conflict) trigger must yield both a weekday prediction
# and a trigger-correlation prediction, end to end through the pure function.
def test_a_known_cross_signal_pattern_yields_matching_predictions():
    diary = [
        _diary(day, 8, "конфликт") if _is_friday(day) else _diary(day, 2) for day in range(21)
    ]

    result = predict_risk(diary=diary)

    assert result.status == tuning.STATUS_OK

    by_kind = {prediction.kind: prediction for prediction in result.predictions}

    assert tuning.KIND_WEEKDAY_SPIKE in by_kind
    assert "петък" in by_kind[tuning.KIND_WEEKDAY_SPIKE].statement

    assert tuning.KIND_TRIGGER_CORRELATION in by_kind
    assert "конфликт" in by_kind[tuning.KIND_TRIGGER_CORRELATION].statement
    assert by_kind[tuning.KIND_TRIGGER_CORRELATION].strategy


# Enough diary to look at, and nothing in it. Distinct from not-enough-data,
# and the two must stay distinguishable — the client says something different
# for each.
def test_a_long_flat_diary_yields_nothing():
    diary = [_diary(day, craving=3) for day in range(21)]

    result = predict_risk(diary=diary)

    assert result.status == tuning.STATUS_OK
    assert result.entry_count == 21
    assert result.predictions == []


def test_an_emotion_tagged_in_chat_correlates_with_elevated_craving():
    high_days = set(_SPREAD_DAYS)
    diary = [_diary(day, craving=8 if day in high_days else 2) for day in range(21)]
    chat = [_chat(day, "тревожност") for day in high_days]

    result = predict_risk(diary=diary, chat=chat)

    prediction = _single(result.predictions, tuning.KIND_EMOTION_CORRELATION)

    assert "тревожност" in prediction.statement
    assert prediction.strategy


def test_a_diary_trigger_correlates_with_elevated_craving():
    high_days = set(_SPREAD_DAYS)
    diary = [
        _diary(day, 8, "конфликт") if day in high_days else _diary(day, 2) for day in range(21)
    ]

    result = predict_risk(diary=diary)

    prediction = _single(result.predictions, tuning.KIND_TRIGGER_CORRELATION)

    assert "конфликт" in prediction.statement
    assert prediction.strategy == tuning.TRIGGER_CORRELATION_STRATEGIES["конфликт"]


# A trigger this service has no curated advice for still produces a
# prediction — inventing nothing, but saying something rather than nothing.
def test_an_unrecognised_trigger_falls_back_to_the_generic_strategy():
    high_days = set(_SPREAD_DAYS)
    diary = [
        _diary(day, 8, "непозната-дума") if day in high_days else _diary(day, 2)
        for day in range(21)
    ]

    result = predict_risk(diary=diary)

    prediction = _single(result.predictions, tuning.KIND_TRIGGER_CORRELATION)

    assert prediction.strategy == tuning.TRIGGER_CORRELATION_STRATEGY_FALLBACK.format(
        trigger="непозната-дума"
    )


def test_missed_tasks_correlate_with_elevated_craving():
    high_days = set(_SPREAD_DAYS)
    diary = [_diary(day, craving=8 if day in high_days else 2) for day in range(21)]
    tasks = [_task(day, completed=day not in high_days) for day in range(21)]

    result = predict_risk(diary=diary, tasks=tasks)

    prediction = _single(result.predictions, tuning.KIND_COMPLETION_CORRELATION)

    assert prediction.strategy


# More than MAXIMUM_PREDICTIONS candidates clear their thresholds; only the
# strongest survive, strongest first, and the weakest of the four is dropped.
def test_predictions_are_ranked_strongest_first_and_capped():
    def craving(day: int) -> int:
        weekday = (START + timedelta(days=day)).weekday()
        return {4: 9, 0: 8, 1: 7, 2: 6}.get(weekday, 2)

    diary = [
        _diary(day, craving(day), "стрес")
        if (START + timedelta(days=day)).weekday() == 0
        else _diary(day, craving(day))
        for day in range(28)
    ]
    chat = [
        _chat(day, "умора")
        for day in range(28)
        if (START + timedelta(days=day)).weekday() == 1
    ]
    tasks = [
        _task(day, completed=(START + timedelta(days=day)).weekday() != 2)
        for day in range(28)
    ]

    result = predict_risk(diary=diary, chat=chat, tasks=tasks)

    assert len(result.predictions) == tuning.MAXIMUM_PREDICTIONS

    strengths = [prediction.strength for prediction in result.predictions]
    assert strengths == sorted(strengths, reverse=True)

    # The weakest of the four candidates — completion, whose delta sits right
    # at its own threshold — is the one this cap drops.
    assert tuning.KIND_COMPLETION_CORRELATION not in {p.kind for p in result.predictions}


def test_every_prediction_has_the_shape_the_backend_stores():
    diary = [
        _diary(day, 8, "конфликт") if _is_friday(day) else _diary(day, 2) for day in range(21)
    ]

    for prediction in predict_risk(diary=diary).predictions:
        as_dict = prediction.as_dict()

        assert set(as_dict) == {"kind", "statement", "strategy", "strength"}
        assert as_dict["kind"] in tuning.KINDS
        assert isinstance(as_dict["statement"], str) and as_dict["statement"]
        assert isinstance(as_dict["strategy"], str) and as_dict["strategy"]


# Stateless: two calls with the same three windows get the same answer.
def test_the_function_is_deterministic():
    diary = [
        _diary(day, 8, "конфликт") if _is_friday(day) else _diary(day, 2) for day in range(21)
    ]

    first = predict_risk(diary=diary).as_dict()
    second = predict_risk(diary=diary).as_dict()

    assert first == second


def _single(predictions: list, kind: str):
    matching = [prediction for prediction in predictions if prediction.kind == kind]

    assert len(matching) == 1, f"expected exactly one {kind}, found {len(matching)}"

    return matching[0]
