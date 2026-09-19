"""Plan generation as a pure function.

The spec's completion check is that low, moderate and high produce visibly
different plans and that every task is a short concrete action, so those are
asserted directly rather than by pinning particular titles.
"""

import pytest

from app import plan_templates as templates
from app import risk_taxonomy as taxonomy
from app.planning import PlanningError, generate_plan

MODES = templates.MODES
LEVELS = templates.LEVELS

# A user whose score was driven entirely by how often they use.
USE_DRIVEN = {taxonomy.SUBSTANCE_USE_FREQUENCY: 1.0}

# One whose score came from how they feel, not what they do.
MOOD_DRIVEN = {taxonomy.DEPRESSIVE_SYMPTOMS: 1.0, taxonomy.MENTAL_STATE: 1.0}


def ids_for(level: str, mode: str = templates.MODE_PROBLEM, breakdown=None) -> list[str]:
    return [task.template_id for task in generate_plan(level, mode, breakdown).tasks]


# ---------------------------------------------------------------------------
# Plans differ by risk level
# ---------------------------------------------------------------------------


@pytest.mark.parametrize("mode", MODES)
def test_the_three_levels_produce_different_plans(mode):
    plans = {level: ids_for(level, mode, USE_DRIVEN) for level in LEVELS}

    assert plans[taxonomy.LEVEL_LOW] != plans[taxonomy.LEVEL_MODERATE]
    assert plans[taxonomy.LEVEL_MODERATE] != plans[taxonomy.LEVEL_HIGH]
    assert plans[taxonomy.LEVEL_LOW] != plans[taxonomy.LEVEL_HIGH]


@pytest.mark.parametrize("mode", MODES)
def test_a_low_risk_plan_shares_little_with_a_high_risk_one(mode):
    """Visibly different, not one task swapped."""
    low = set(ids_for(taxonomy.LEVEL_LOW, mode, USE_DRIVEN))
    high = set(ids_for(taxonomy.LEVEL_HIGH, mode, USE_DRIVEN))

    assert len(low & high) < min(len(low), len(high))


@pytest.mark.parametrize("mode", MODES)
def test_each_level_gets_the_number_of_tasks_configured_for_it(mode):
    for level in LEVELS:
        assert len(ids_for(level, mode)) == templates.TASKS_PER_LEVEL[level]


@pytest.mark.parametrize("mode", MODES)
def test_a_low_risk_plan_contains_no_crisis_task(mode):
    """A crisis task in a low-risk plan would read as an alarm nobody raised."""
    plan = generate_plan(taxonomy.LEVEL_LOW, mode, USE_DRIVEN)
    essential = {t.id for t in templates.TASK_TEMPLATES if t.essential}

    assert not {task.template_id for task in plan.tasks} & essential


# The safety rule: at high risk, help-seeking is in the plan whatever drove the
# score. Without this, a score driven purely by frequency of use would crowd
# "tell someone" out by ranking.
@pytest.mark.parametrize("mode", MODES)
@pytest.mark.parametrize("breakdown", [USE_DRIVEN, MOOD_DRIVEN, {}, None])
def test_a_high_risk_plan_always_offers_a_way_to_get_help(mode, breakdown):
    plan = generate_plan(taxonomy.LEVEL_HIGH, mode, breakdown)

    assert any(task.tag == templates.TAG_SUPPORT for task in plan.tasks)


@pytest.mark.parametrize("mode", MODES)
def test_every_essential_task_for_a_level_is_in_the_plan(mode):
    for level in LEVELS:
        essential = {
            t.id
            for t in templates.TASK_TEMPLATES
            if t.essential and mode in t.modes and level in t.levels
        }

        assert essential <= set(ids_for(level, mode, USE_DRIVEN))


# ---------------------------------------------------------------------------
# Plans differ by mode
# ---------------------------------------------------------------------------


@pytest.mark.parametrize("level", LEVELS)
def test_the_three_modes_produce_different_plans(level):
    plans = {mode: ids_for(level, mode, USE_DRIVEN) for mode in MODES}

    assert len({tuple(ids) for ids in plans.values()}) == len(MODES)


@pytest.mark.parametrize("level", LEVELS)
@pytest.mark.parametrize("mode", MODES)
def test_a_plan_only_contains_tasks_written_for_that_mode(level, mode):
    """A parent is never handed a task written for the young person."""
    by_id = {template.id: template for template in templates.TASK_TEMPLATES}

    for template_id in ids_for(level, mode, USE_DRIVEN):
        assert mode in by_id[template_id].modes


@pytest.mark.parametrize("level", LEVELS)
@pytest.mark.parametrize("mode", MODES)
def test_a_plan_only_contains_tasks_appropriate_to_that_level(level, mode):
    by_id = {template.id: template for template in templates.TASK_TEMPLATES}

    for template_id in ids_for(level, mode, USE_DRIVEN):
        assert level in by_id[template_id].levels


@pytest.mark.parametrize("level", LEVELS)
@pytest.mark.parametrize("mode", MODES)
def test_every_mode_and_level_produces_a_full_plan(level, mode):
    """No combination may leave the user with an empty or half-empty screen."""
    assert len(generate_plan(level, mode).tasks) == templates.TASKS_PER_LEVEL[level]


# ---------------------------------------------------------------------------
# Personalisation by what the assessment flagged
# ---------------------------------------------------------------------------


def test_two_people_at_the_same_level_get_different_plans_for_different_reasons():
    use = ids_for(taxonomy.LEVEL_MODERATE, breakdown=USE_DRIVEN)
    mood = ids_for(taxonomy.LEVEL_MODERATE, breakdown=MOOD_DRIVEN)

    assert use != mood


def test_a_flagged_dimension_pulls_its_tasks_into_the_plan():
    plan = generate_plan(taxonomy.LEVEL_MODERATE, templates.MODE_PROBLEM, USE_DRIVEN)

    assert any(task.dimension == taxonomy.SUBSTANCE_USE_FREQUENCY for task in plan.tasks)


def test_an_unanswered_dimension_does_not_rank_as_a_perfect_answer():
    """None means not asked, and must not be read as a ratio at either end."""
    absent = ids_for(taxonomy.LEVEL_MODERATE, breakdown={taxonomy.SOCIAL_CONTACTS: None})
    empty = ids_for(taxonomy.LEVEL_MODERATE, breakdown={})

    assert absent == empty


def test_a_ratio_outside_zero_to_one_cannot_distort_the_ranking():
    absurd = ids_for(taxonomy.LEVEL_MODERATE, breakdown={taxonomy.SUBSTANCE_USE_FREQUENCY: 99.0})
    capped = ids_for(taxonomy.LEVEL_MODERATE, breakdown={taxonomy.SUBSTANCE_USE_FREQUENCY: 1.0})

    assert absurd == capped


def test_a_breakdown_naming_something_unknown_is_ignored_not_fatal():
    assert ids_for(taxonomy.LEVEL_MODERATE, breakdown={"astrology": 1.0}) == ids_for(
        taxonomy.LEVEL_MODERATE, breakdown={}
    )


# ---------------------------------------------------------------------------
# Every task is a short, concrete action
# ---------------------------------------------------------------------------


@pytest.mark.parametrize("level", LEVELS)
@pytest.mark.parametrize("mode", MODES)
def test_every_task_is_short_and_says_something(level, mode):
    for task in generate_plan(level, mode, USE_DRIVEN).tasks:
        assert task.title.strip()
        assert task.description.strip()

        # Short enough to read on a phone at a glance, which is the whole point
        # of a plan made of small steps.
        assert len(task.title) <= 60
        assert len(task.description) <= 160


@pytest.mark.parametrize("level", LEVELS)
@pytest.mark.parametrize("mode", MODES)
def test_no_task_appears_twice_in_a_plan(level, mode):
    ids = ids_for(level, mode, USE_DRIVEN)

    assert len(ids) == len(set(ids))


@pytest.mark.parametrize("level", LEVELS)
@pytest.mark.parametrize("mode", MODES)
def test_every_task_carries_a_known_tag(level, mode):
    for task in generate_plan(level, mode).tasks:
        assert task.tag in templates.TAGS


@pytest.mark.parametrize("level", LEVELS)
@pytest.mark.parametrize("mode", MODES)
def test_a_task_names_a_real_dimension_or_none_at_all(level, mode):
    for task in generate_plan(level, mode, USE_DRIVEN).tasks:
        assert task.dimension is None or task.dimension in taxonomy.DIMENSIONS


# ---------------------------------------------------------------------------
# The shape of a week
# ---------------------------------------------------------------------------


@pytest.mark.parametrize("level", LEVELS)
@pytest.mark.parametrize("mode", MODES)
def test_a_plan_covers_roughly_a_week(level, mode):
    plan = generate_plan(level, mode)

    assert plan.days == templates.PLAN_DAYS
    assert all(0 <= task.day_offset < plan.days for task in plan.tasks)


@pytest.mark.parametrize("level", LEVELS)
@pytest.mark.parametrize("mode", MODES)
def test_something_is_doable_today(level, mode):
    """The user must never open the plan and find the first task is on Thursday."""
    assert any(task.day_offset == 0 for task in generate_plan(level, mode).tasks)


@pytest.mark.parametrize("level", LEVELS)
@pytest.mark.parametrize("mode", MODES)
def test_no_day_is_overloaded(level, mode):
    plan = generate_plan(level, mode)
    per_day: dict[int, int] = {}

    for task in plan.tasks:
        per_day[task.day_offset] = per_day.get(task.day_offset, 0) + 1

    assert max(per_day.values()) <= templates.MAX_TASKS_PER_DAY


@pytest.mark.parametrize("level", LEVELS)
@pytest.mark.parametrize("mode", MODES)
def test_a_plan_is_titled(level, mode):
    assert generate_plan(level, mode).title.strip()


# ---------------------------------------------------------------------------
# Determinism and refusals
# ---------------------------------------------------------------------------


def test_the_same_assessment_always_produces_the_same_plan():
    first = generate_plan(taxonomy.LEVEL_HIGH, templates.MODE_PROBLEM, USE_DRIVEN).as_dict()

    for _ in range(5):
        again = generate_plan(taxonomy.LEVEL_HIGH, templates.MODE_PROBLEM, USE_DRIVEN).as_dict()

        assert again == first


def test_an_unknown_level_is_refused_rather_than_planned_around():
    with pytest.raises(PlanningError, match="not a risk level"):
        generate_plan("catastrophic", templates.MODE_PROBLEM)


def test_a_pending_assessment_has_no_plan_to_generate():
    """ "pending" is the absence of a level, not one of them."""
    with pytest.raises(PlanningError, match="not a risk level"):
        generate_plan("pending", templates.MODE_PROBLEM)


def test_an_unknown_mode_is_refused():
    with pytest.raises(PlanningError, match="not a mode"):
        generate_plan(taxonomy.LEVEL_LOW, "sibling")


# ---------------------------------------------------------------------------
# The library itself
# ---------------------------------------------------------------------------


def test_every_template_id_is_unique():
    ids = [template.id for template in templates.TASK_TEMPLATES]

    assert len(ids) == len(set(ids))


def test_every_template_is_reachable_from_some_mode_and_level():
    """A template nobody can be shown is a typo, not a feature."""
    for template in templates.TASK_TEMPLATES:
        assert template.modes, template.id
        assert template.levels, template.id
        assert set(template.modes) <= set(MODES), template.id
        assert set(template.levels) <= set(LEVELS), template.id


def test_every_template_names_only_real_dimensions():
    for template in templates.TASK_TEMPLATES:
        assert set(template.dimensions) <= set(taxonomy.DIMENSIONS), template.id


def test_every_level_has_a_title_in_every_mode():
    for mode in MODES:
        for level in LEVELS:
            assert templates.PLAN_TITLES[mode][level].strip()
