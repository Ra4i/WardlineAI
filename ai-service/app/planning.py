"""Turning a scored assessment into a week of concrete tasks.

Selection only — every word a user reads comes from ``plan_templates``, and
every number this module uses is defined there too.

The method, in full:

1. Templates are filtered to those written for the user's mode and appropriate
   to their risk level. A parent is never shown a task written for the young
   person, and a low-risk plan never contains a crisis task.
2. Tasks marked essential for that level are taken first, whatever the answers
   said — at high risk the help-seeking tasks belong in the plan even when the
   score was driven entirely by something else.
3. The remaining places are filled by how well a template matches what the
   assessment actually flagged: a task addressing a dimension the user answered
   badly on ranks above one that does not.
4. The configured number of tasks for that level is taken in that order.
5. They are spread across the days of the plan, one per day, so the list opens
   with a single thing to do today rather than a week of homework.

Deterministic throughout: the same assessment produces the same plan, and ties
are broken by the library's own order rather than by anything that varies
between calls. Nothing here is persisted — the caller gets JSON and the C#
backend owns storage.
"""

from dataclasses import dataclass

from app import plan_templates as templates
from app import scoring_config as scoring


class PlanningError(ValueError):
    """A request that cannot produce a plan, as opposed to one that produces a short plan."""


@dataclass(frozen=True)
class PlanTask:
    """One task in a generated plan."""

    template_id: str
    title: str
    description: str
    tag: str
    # Which risk dimension earned this task its place, or None if it was
    # included as generally useful rather than because of an answer.
    dimension: str | None
    # Days from the start of the plan. 0 is today, which is what makes "what
    # can I do today" answerable from the list.
    day_offset: int

    def as_dict(self) -> dict[str, object]:
        return {
            "templateId": self.template_id,
            "title": self.title,
            "description": self.description,
            "tag": self.tag,
            "dimension": self.dimension,
            "dayOffset": self.day_offset,
        }


@dataclass(frozen=True)
class Plan:
    title: str
    level: str
    mode: str
    days: int
    tasks: list[PlanTask]

    def as_dict(self) -> dict[str, object]:
        return {
            "title": self.title,
            "level": self.level,
            "mode": self.mode,
            "days": self.days,
            "tasks": [task.as_dict() for task in self.tasks],
        }


def generate_plan(level: str, mode: str, breakdown: dict[str, float | None] | None = None) -> Plan:
    """Build a plan for a scored assessment.

    ``breakdown`` maps a dimension to its 0..1 ratio from scoring — the same
    numbers POST /score-risk returned. It is optional: without it a plan is
    still built from the level and mode, just without the personalisation that
    pulls tasks toward what the user actually reported.
    """
    if level not in templates.LEVELS:
        raise PlanningError(f"'{level}' is not a risk level this service plans for.")

    if mode not in templates.MODES:
        raise PlanningError(f"'{mode}' is not a mode this service plans for.")

    ratios = _clean(breakdown or {})

    candidates = [
        template
        for template in templates.TASK_TEMPLATES
        if mode in template.modes and level in template.levels
    ]

    if not candidates:
        # Unreachable with the library as written, and a test pins that for
        # every mode and level. Raising rather than returning an empty plan
        # keeps "no tasks" from ever reaching a user.
        raise PlanningError(f"No task templates exist for mode '{mode}' at level '{level}'.")

    wanted = templates.TASKS_PER_LEVEL[level]

    # Essential first, then by match, then by the library's order. Enumerate
    # supplies the index so equally-ranked tasks keep a stable, documented order
    # instead of whatever sort happens to do.
    ranked = sorted(
        enumerate(candidates),
        key=lambda pair: (not pair[1].essential, -_match_score(pair[1], ratios), pair[0]),
    )

    chosen = [template for _, template in ranked[:wanted]]

    return Plan(
        title=templates.PLAN_TITLES[mode][level],
        level=level,
        mode=mode,
        days=templates.PLAN_DAYS,
        tasks=[
            PlanTask(
                template_id=template.id,
                title=template.title,
                description=template.description,
                tag=template.tag,
                dimension=_leading_dimension(template, ratios),
                day_offset=_day_for(index),
            )
            for index, template in enumerate(chosen)
        ],
    )


def _match_score(template: templates.TaskTemplate, ratios: dict[str, float]) -> float:
    """How well a task answers what the assessment flagged.

    A task addressing a dimension the user answered badly on scores high; one
    addressing a dimension they are fine on scores near zero. Tasks tied to no
    dimension score zero and act as the general-purpose filler that rounds a
    plan out — which is why they sit at the end of the ranking rather than
    being excluded.
    """
    if not template.dimensions:
        return 0.0

    return templates.DIMENSION_MATCH_WEIGHT * max(
        (ratios.get(dimension, 0.0) for dimension in template.dimensions), default=0.0
    )


def _leading_dimension(
    template: templates.TaskTemplate, ratios: dict[str, float]
) -> str | None:
    """The dimension that earned this task its place, for the plan's own record."""
    if not template.dimensions:
        return None

    # Highest ratio wins; with no breakdown at all, the template's first listed
    # dimension stands, so the field is never silently empty.
    return max(template.dimensions, key=lambda dimension: (ratios.get(dimension, 0.0)))


def _day_for(index: int) -> int:
    """Spread tasks over the plan's days, at most MAX_TASKS_PER_DAY on each."""
    return (index // templates.MAX_TASKS_PER_DAY) % templates.PLAN_DAYS


def _clean(breakdown: dict[str, float | None]) -> dict[str, float]:
    """Keep the ratios that are usable, drop the rest rather than guessing.

    An unanswered dimension arrives as None from scoring and is simply absent
    here: it must not be read as a ratio of 0.0, which would rank tasks as
    though the user had answered "never".
    """
    usable: dict[str, float] = {}

    for dimension, ratio in breakdown.items():
        if dimension not in scoring.DIMENSION_WEIGHTS or ratio is None:
            continue

        if not isinstance(ratio, int | float) or isinstance(ratio, bool):
            continue

        usable[dimension] = max(0.0, min(1.0, float(ratio)))

    return usable
