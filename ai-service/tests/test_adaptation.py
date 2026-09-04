"""Daily adaptation as a pure function.

The spec's completion check is that simulated high- and low-completion
histories produce visibly different next-task sets, so that is asserted
directly: not that particular titles come back, but that the two batches differ
and that they differ in the right direction.

No scheduler, no clock and no database appear anywhere in this file. That is the
point of the function being pure — the nightly job in the C# backend supplies
the history, and none of the behaviour below depends on it having run.
"""

import pytest

from app import adaptation_config as tuning
from app import plan_templates as templates
from app import scoring_config as scoring
from app.adaptation import AdaptationError, CompletionRecord, adapt_tasks

MODES = templates.MODES
LEVELS = templates.LEVELS

# ---------------------------------------------------------------------------
# Building histories
# ---------------------------------------------------------------------------


def candidates(level: str, mode: str) -> list[templates.TaskTemplate]:
    """The templates the library would offer for this mode and level."""
    return [
        template
        for template in templates.TASK_TEMPLATES
        if mode in template.modes and level in template.levels
    ]


def history(level: str, mode: str, outcomes: list[bool]) -> list[CompletionRecord]:
    """A history of the library's own tasks, one per outcome, oldest first.

    Real tasks rather than invented ids, because what a person completed is what
    the effort reference is read from: a history of ids the library has never
    heard of would exercise the fallback rather than the method.

    Drawn from the gentle half of the pool, for two reasons. The library still
    has material the user has not seen — a history covering every template
    exhausts it, which is the "nothing new to generate" case and has its own
    tests below. And there is still something harder to advance to: someone who
    has already done every stretch task their level offers cannot be given a
    harder one, so a fixture that started there would be asserting something the
    library cannot deliver rather than something the method gets wrong.
    """
    pool = candidates(level, mode)
    gentlest_first = sorted(pool, key=lambda template: template.effort)
    drawn = gentlest_first[: max(1, len(pool) // 2)]

    return [
        CompletionRecord(
            completed=outcome,
            template_id=drawn[index % len(drawn)].id,
            tag=drawn[index % len(drawn)].tag,
        )
        for index, outcome in enumerate(outcomes)
    ]


def keeping_up(level: str, mode: str, days: int = 8) -> list[CompletionRecord]:
    """Someone who does what the plan asks."""
    return history(level, mode, [True] * days)


def falling_behind(level: str, mode: str, days: int = 8) -> list[CompletionRecord]:
    """Someone who manages the first task and then very little.

    One completion rather than none on purpose: it gives the method a category
    that worked, which is what a reinforcing batch is supposed to return to.
    """
    return history(level, mode, [True] + [False] * (days - 1))


def ids_of(adaptation) -> list[str]:
    return [task.template_id for task in adaptation.tasks]


def mean_effort(adaptation) -> float:
    return sum(task.effort for task in adaptation.tasks) / len(adaptation.tasks)


# ---------------------------------------------------------------------------
# The completion check: high and low histories diverge
# ---------------------------------------------------------------------------


@pytest.mark.parametrize("mode", MODES)
@pytest.mark.parametrize("level", LEVELS)
def test_high_and_low_completion_produce_different_batches(level, mode):
    strong = adapt_tasks(keeping_up(level, mode), level, mode)
    weak = adapt_tasks(falling_behind(level, mode), level, mode)

    assert ids_of(strong) != ids_of(weak)


@pytest.mark.parametrize("mode", MODES)
@pytest.mark.parametrize("level", LEVELS)
def test_keeping_up_earns_a_harder_batch_than_falling_behind(level, mode):
    """The direction of change, which is the whole feature."""
    strong = adapt_tasks(keeping_up(level, mode), level, mode)
    weak = adapt_tasks(falling_behind(level, mode), level, mode)

    assert mean_effort(strong) > mean_effort(weak)


@pytest.mark.parametrize("mode", MODES)
@pytest.mark.parametrize("level", LEVELS)
def test_the_two_histories_are_read_as_the_opposite_directions(level, mode):
    assert adapt_tasks(keeping_up(level, mode), level, mode).direction == (
        tuning.DIRECTION_ADVANCE
    )
    assert adapt_tasks(falling_behind(level, mode), level, mode).direction == (
        tuning.DIRECTION_REINFORCE
    )


@pytest.mark.parametrize("mode", MODES)
@pytest.mark.parametrize("level", LEVELS)
def test_the_completion_rate_is_reported_as_measured(level, mode):
    strong = adapt_tasks(keeping_up(level, mode, days=8), level, mode)
    weak = adapt_tasks(falling_behind(level, mode, days=8), level, mode)

    assert strong.completion_rate == 1.0
    assert weak.completion_rate == pytest.approx(1 / 8)


# ---------------------------------------------------------------------------
# Falling behind is never answered with more
# ---------------------------------------------------------------------------


@pytest.mark.parametrize("mode", MODES)
@pytest.mark.parametrize("level", LEVELS)
def test_falling_behind_never_aims_above_what_was_managed(level, mode):
    """The invariant the module exists to keep.

    A plan that escalates on someone who is already missing tasks is how it
    becomes one more thing they are failing at.
    """
    weak = adapt_tasks(falling_behind(level, mode), level, mode)

    assert weak.target_effort <= weak.managed_effort


@pytest.mark.parametrize("mode", MODES)
@pytest.mark.parametrize("level", LEVELS)
def test_falling_behind_gets_the_gentlest_tasks_the_library_holds(level, mode):
    """The same invariant as reached rather than aimed at.

    Stated as "the gentlest available" rather than "never above what they
    managed" because a batch can be larger than the pool's gentle end: three
    tasks out of a library with two easy ones has to take a third from
    somewhere, and it should be the easiest one left.
    """
    weak = adapt_tasks(falling_behind(level, mode), level, mode)

    available = sorted(template.effort for template in candidates(level, mode))

    assert sorted(task.effort for task in weak.tasks) == available[: len(weak.tasks)]


@pytest.mark.parametrize("mode", MODES)
@pytest.mark.parametrize("level", LEVELS)
def test_falling_behind_repeats_something_that_worked(level, mode):
    weak = adapt_tasks(falling_behind(level, mode), level, mode)

    assert any(task.repeated for task in weak.tasks)


@pytest.mark.parametrize("mode", MODES)
@pytest.mark.parametrize("level", LEVELS)
def test_completing_nothing_still_produces_the_gentlest_tasks_rather_than_none(level, mode):
    nothing = history(level, mode, [False] * 6)
    weak = adapt_tasks(nothing, level, mode)

    gentlest = min(template.effort for template in candidates(level, mode))

    assert weak.tasks
    assert weak.direction == tuning.DIRECTION_REINFORCE
    assert weak.tasks[0].effort == gentlest


# ---------------------------------------------------------------------------
# Keeping up earns new material
# ---------------------------------------------------------------------------


@pytest.mark.parametrize("mode", MODES)
@pytest.mark.parametrize("level", LEVELS)
def test_keeping_up_brings_tasks_the_user_has_not_had(level, mode):
    """Provided the library still has some, which the next test pins separately."""
    pool = candidates(level, mode)
    seen = pool[:2]

    done = [
        CompletionRecord(completed=True, template_id=template.id, tag=template.tag)
        for template in seen
    ]

    strong = adapt_tasks(done, level, mode)

    assert any(not task.repeated for task in strong.tasks)


def test_keeping_up_moves_off_a_category_just_used():
    """Varied, not just harder: four connection tasks do not earn a fifth."""
    level, mode = scoring.LEVEL_MODERATE, templates.MODE_PROBLEM

    connection = [
        template for template in candidates(level, mode) if template.tag == templates.TAG_CONNECTION
    ]

    assert connection, "the fixture assumes the library has connection tasks here"

    done = [
        CompletionRecord(completed=True, template_id=template.id, tag=template.tag)
        for template in connection
    ]

    strong = adapt_tasks(done, level, mode)

    assert any(task.tag != templates.TAG_CONNECTION for task in strong.tasks)


# ---------------------------------------------------------------------------
# Nothing new to generate
# ---------------------------------------------------------------------------


@pytest.mark.parametrize("mode", MODES)
@pytest.mark.parametrize("level", LEVELS)
def test_a_user_who_has_seen_everything_still_gets_a_batch(level, mode):
    """The validation requirement: repetition, never an empty list."""
    pool = candidates(level, mode)

    # Everything in the window seen and everything completed, so the advancing
    # path is the one that runs out of material.
    seen_everything = [
        CompletionRecord(completed=True, template_id=template.id, tag=template.tag)
        for template in pool
    ][-tuning.HISTORY_WINDOW :]

    adaptation = adapt_tasks(seen_everything, level, mode)

    assert adaptation.tasks
    assert len(adaptation.tasks) == tuning.TASKS_PER_ADAPTATION[level]


def test_running_out_of_new_tasks_repeats_the_last_successful_category():
    """The named fallback, on a mode and level whose library is small enough to exhaust."""
    level, mode = scoring.LEVEL_LOW, templates.MODE_FRIEND
    pool = candidates(level, mode)

    assert len(pool) <= tuning.HISTORY_WINDOW, "the fixture assumes the whole pool fits the window"

    done = [
        CompletionRecord(completed=True, template_id=template.id, tag=template.tag)
        for template in pool
    ]

    adaptation = adapt_tasks(done, level, mode)

    assert adaptation.direction == tuning.DIRECTION_REPEAT
    assert adaptation.tasks
    assert all(task.repeated for task in adaptation.tasks)

    # The category of the last thing they completed, come round again.
    assert adaptation.tasks[0].tag == pool[-1].tag


def test_running_out_with_nothing_ever_completed_still_returns_tasks():
    """No successful category to repeat is not a reason to return an empty batch."""
    level, mode = scoring.LEVEL_LOW, templates.MODE_FRIEND
    pool = candidates(level, mode)

    given = [
        CompletionRecord(completed=False, template_id=template.id, tag=template.tag)
        for template in pool
    ]

    adaptation = adapt_tasks(given, level, mode)

    assert adaptation.tasks
    assert all(task.effort <= adaptation.managed_effort for task in adaptation.tasks)


# ---------------------------------------------------------------------------
# A history with nothing in it
# ---------------------------------------------------------------------------


@pytest.mark.parametrize("mode", MODES)
@pytest.mark.parametrize("level", LEVELS)
def test_a_plan_with_no_history_yet_gets_new_material_not_repeats(level, mode):
    """All of someone's days still ahead of them is not a fortnight of failure."""
    adaptation = adapt_tasks([], level, mode)

    assert adaptation.direction == tuning.DIRECTION_STEADY
    assert adaptation.completion_rate is None
    assert adaptation.tasks
    assert all(not task.repeated for task in adaptation.tasks)


# ---------------------------------------------------------------------------
# What a batch looks like
# ---------------------------------------------------------------------------


@pytest.mark.parametrize("mode", MODES)
@pytest.mark.parametrize("level", LEVELS)
def test_a_batch_is_the_size_configured_for_the_level(level, mode):
    adaptation = adapt_tasks(keeping_up(level, mode), level, mode)

    assert len(adaptation.tasks) == tuning.TASKS_PER_ADAPTATION[level]


@pytest.mark.parametrize("mode", MODES)
@pytest.mark.parametrize("level", LEVELS)
def test_a_batch_never_repeats_a_task_within_itself(level, mode):
    ids = ids_of(adapt_tasks(keeping_up(level, mode), level, mode))

    assert len(ids) == len(set(ids))


@pytest.mark.parametrize("mode", MODES)
@pytest.mark.parametrize("level", LEVELS)
def test_a_batch_is_spread_over_the_days_ahead(level, mode):
    tasks = adapt_tasks(keeping_up(level, mode), level, mode).tasks
    offsets = [task.day_offset for task in tasks]

    assert offsets[0] == 0
    assert offsets == sorted(offsets)
    assert all(0 <= offset < tuning.BATCH_DAYS for offset in offsets)


@pytest.mark.parametrize("mode", MODES)
@pytest.mark.parametrize("level", LEVELS)
def test_every_task_is_something_a_person_could_do(level, mode):
    for task in adapt_tasks(keeping_up(level, mode), level, mode).tasks:
        assert task.title.strip()
        assert task.description.strip()
        assert task.tag in templates.TAGS
        assert templates.EFFORT_MIN <= task.effort <= templates.EFFORT_MAX


def test_a_caller_can_ask_for_a_different_number_of_tasks():
    level, mode = scoring.LEVEL_MODERATE, templates.MODE_PROBLEM

    assert len(adapt_tasks(keeping_up(level, mode), level, mode, count=1).tasks) == 1


def test_a_batch_of_no_tasks_is_not_something_a_caller_may_ask_for():
    with pytest.raises(AdaptationError):
        adapt_tasks([], scoring.LEVEL_LOW, templates.MODE_PROBLEM, count=0)


# ---------------------------------------------------------------------------
# What the history is read as
# ---------------------------------------------------------------------------


def test_only_the_recent_window_counts():
    """An old bad fortnight is not held against someone forever."""
    level, mode = scoring.LEVEL_MODERATE, templates.MODE_PROBLEM

    old_failures = history(level, mode, [False] * 20)
    recent_successes = history(level, mode, [True] * tuning.HISTORY_WINDOW)

    adaptation = adapt_tasks(old_failures + recent_successes, level, mode)

    assert adaptation.completion_rate == 1.0
    assert adaptation.direction == tuning.DIRECTION_ADVANCE

    # And the reverse: recent failures are not offset by an old good run.
    reversed_run = adapt_tasks(recent_successes + old_failures, level, mode)

    assert reversed_run.direction == tuning.DIRECTION_REINFORCE


def test_a_task_whose_template_is_unknown_still_counts_toward_the_rate():
    """A row predating this feature carries no template id. It is still evidence."""
    level, mode = scoring.LEVEL_MODERATE, templates.MODE_PROBLEM

    anonymous = [CompletionRecord(completed=True) for _ in range(8)]
    adaptation = adapt_tasks(anonymous, level, mode)

    assert adaptation.completion_rate == 1.0
    assert adaptation.direction == tuning.DIRECTION_ADVANCE

    # Nothing is known about what they managed, so the batch does not escalate
    # off the baseline — a plan must not get harder on evidence it cannot read.
    assert adaptation.managed_effort == tuning.BASELINE_EFFORT


def test_a_task_that_was_given_but_not_done_does_not_raise_the_reference():
    """Being handed a hard task is not the same as having done one."""
    level, mode = scoring.LEVEL_HIGH, templates.MODE_PROBLEM
    pool = candidates(level, mode)

    hardest = max(pool, key=lambda template: template.effort)

    given = [CompletionRecord(completed=False, template_id=hardest.id, tag=hardest.tag)]

    assert adapt_tasks(given, level, mode).managed_effort == tuning.BASELINE_EFFORT


# ---------------------------------------------------------------------------
# Determinism, and the guarantees the library itself has to keep
# ---------------------------------------------------------------------------


@pytest.mark.parametrize("mode", MODES)
@pytest.mark.parametrize("level", LEVELS)
def test_the_same_history_always_produces_the_same_batch(level, mode):
    given = keeping_up(level, mode)

    assert ids_of(adapt_tasks(given, level, mode)) == ids_of(adapt_tasks(given, level, mode))


@pytest.mark.parametrize("mode", MODES)
@pytest.mark.parametrize("level", LEVELS)
def test_adaptation_has_somewhere_to_move_for_every_mode_and_level(level, mode):
    """Without two difficulties to choose between, adaptation would be a no-op."""
    efforts = {template.effort for template in candidates(level, mode)}

    assert len(efforts) >= 2


@pytest.mark.parametrize("mode", MODES)
@pytest.mark.parametrize("level", LEVELS)
def test_a_batch_never_contains_a_task_written_for_another_mode_or_level(level, mode):
    allowed = {template.id for template in candidates(level, mode)}

    for given in ([], keeping_up(level, mode), falling_behind(level, mode)):
        assert set(ids_of(adapt_tasks(given, level, mode))) <= allowed


def test_an_unknown_level_or_mode_is_refused_rather_than_guessed_at():
    with pytest.raises(AdaptationError):
        adapt_tasks([], "catastrophic", templates.MODE_PROBLEM)

    with pytest.raises(AdaptationError):
        adapt_tasks([], scoring.LEVEL_LOW, "teacher")
