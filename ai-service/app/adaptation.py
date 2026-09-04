"""Choosing tomorrow's tasks from how the last two weeks actually went.

A pure function of its inputs. ``adapt_tasks`` reads a completion history, a
risk level and a mode, consults the template library, and returns the next
batch. It touches no clock, no database and no network, which is what makes the
behaviour below testable without a scheduler: the nightly job in the C# backend
supplies the history and stores the result, and nothing about the method depends
on it having run at night.

The method, in full:

1. The completion rate over the recent window puts the batch in one of three
   directions. Keeping up earns ``advance``; falling behind earns ``reinforce``;
   in between is ``steady``.
2. A reference effort is taken from the history — the hardest thing the person
   actually completed. Nothing they merely received counts, only what they did.
3. Advance aims one step above that, steady aims at it, reinforce aims below it.
   Reinforce never aims above it, whatever else is true, and reaches past it
   only when the library has run out of gentler tasks to fill the batch with.
4. Candidates are ranked for that direction: advance prefers unseen tasks near
   the target effort with a tag they have not just had, reinforce prefers the
   gentlest tasks and the ones they already completed.
5. The level's batch size is taken in that order and spread over the days ahead.

Falling behind never produces a harder list. That is the one invariant worth
stating as a rule rather than as a consequence, and ``adaptation_config`` says
why.

Deterministic: the same history produces the same batch, and ties break on the
library's own order rather than on anything that varies between calls.
"""

from dataclasses import dataclass, field

from app import adaptation_config as tuning
from app import plan_templates as templates


class AdaptationError(ValueError):
    """A request that cannot produce a batch, as opposed to one that produces a small batch."""


@dataclass(frozen=True)
class CompletionRecord:
    """One task the user was given, and what became of it.

    Ordered oldest first by the caller. Order is the only notion of time this
    module has — deliberately, so that "most recent" cannot depend on a clock, a
    timezone, or how the backend happens to store a date.

    ``template_id`` and ``tag`` are both optional because a task row predating
    this feature carries neither. A record with no template is still counted in
    the completion rate: whether someone did the thing is known even when which
    thing it was has been lost.
    """

    completed: bool
    template_id: str | None = None
    tag: str | None = None


@dataclass(frozen=True)
class DiarySignal:
    """EXTENSION POINT — diary-informed adaptation, wired after TASK-014/015.

    NOT IMPLEMENTED YET, and deliberately so: there is no diary to read from
    yet. The seam is declared here rather than added later because the shape of
    the eventual change matters — mood belongs alongside completion as an input
    to this same pure function, not as a second adaptation pass layered on top.

    When it is wired, ``_diary_adjustment`` below should be the only function
    that needs to change, and it must move the effort target rather than the
    completion rate: a bad week is a reason to ask less of someone, never a
    reason to record that they did less than they did.
    """

    # Left empty on purpose. Filling this in is TASK-014/015's job.
    placeholder: None = None


@dataclass(frozen=True)
class AdaptedTask:
    """One task in an adapted batch."""

    template_id: str
    title: str
    description: str
    tag: str
    dimension: str | None
    effort: int

    # Days from the day the batch is applied. 0 is that day.
    day_offset: int

    # True when the user has had this task before. Not a flaw: repetition is how
    # a reinforcing batch works, and the flag exists so the backend and the
    # screen can tell a repeat from something new rather than guess.
    repeated: bool

    def as_dict(self) -> dict[str, object]:
        return {
            "templateId": self.template_id,
            "title": self.title,
            "description": self.description,
            "tag": self.tag,
            "dimension": self.dimension,
            "effort": self.effort,
            "dayOffset": self.day_offset,
            "repeated": self.repeated,
        }


@dataclass(frozen=True)
class Adaptation:
    level: str
    mode: str

    # Which way the batch moved, and the number that decided it. Both are
    # reported so a run can be explained afterwards from its output alone,
    # rather than by re-deriving it from the history.
    direction: str

    # None when there is no history to measure — a plan whose tasks are all
    # still ahead of the user. Not 0.0, which would read as "completed none of
    # them" and pull the batch down for someone who has missed nothing.
    completion_rate: float | None

    # The effort the batch was aimed at, and the hardest thing the history shows
    # they completed.
    target_effort: int
    managed_effort: int

    tasks: list[AdaptedTask] = field(default_factory=list)

    def as_dict(self) -> dict[str, object]:
        return {
            "level": self.level,
            "mode": self.mode,
            "direction": self.direction,
            "completionRate": self.completion_rate,
            "targetEffort": self.target_effort,
            "managedEffort": self.managed_effort,
            "tasks": [task.as_dict() for task in self.tasks],
        }


def adapt_tasks(
    history: list[CompletionRecord],
    level: str,
    mode: str,
    count: int | None = None,
    diary: DiarySignal | None = None,
) -> Adaptation:
    """Choose the next batch of tasks for someone partway through a plan.

    ``history`` is their recent tasks, oldest first; only tasks whose day has
    passed belong in it, so a plan's unstarted days are not counted as failures.
    ``count`` overrides the level's batch size, for a caller that wants one task
    rather than the usual few. ``diary`` is the extension point described on
    ``DiarySignal`` and is not read yet.

    Never returns an empty batch. If the library has nothing the user has not
    already seen, the most recently successful category comes round again:
    repetition is a worse outcome than novelty and a far better one than a plan
    that appears to have quietly stopped.
    """
    if level not in templates.LEVELS:
        raise AdaptationError(f"'{level}' is not a risk level this service adapts for.")

    if mode not in templates.MODES:
        raise AdaptationError(f"'{mode}' is not a mode this service adapts for.")

    recent = _recent(history)

    candidates = [
        template
        for template in templates.TASK_TEMPLATES
        if mode in template.modes and level in template.levels
    ]

    if not candidates:
        # The same guarantee plan generation makes, for the same reason: "no
        # tasks" must never reach a user. A test pins that this is unreachable
        # for every mode and level.
        raise AdaptationError(f"No task templates exist for mode '{mode}' at level '{level}'.")

    wanted = _batch_size(level, count)

    rate = _completion_rate(recent)
    direction = _direction(rate)

    efforts = {template.id: template.effort for template in templates.TASK_TEMPLATES}
    managed = _managed_effort(recent, efforts)
    target = _target_effort(direction, managed, diary)

    seen = {record.template_id for record in recent if record.template_id}
    completed = {record.template_id for record in recent if record.completed and record.template_id}
    recent_tags = _recent_tags(recent)
    successful_tags = {record.tag for record in recent if record.completed and record.tag}

    if direction == tuning.DIRECTION_REINFORCE:
        ranked = sorted(
            enumerate(candidates),
            key=lambda pair: (
                # Anything harder than they have actually managed sinks to
                # the bottom, whatever the rest of the key says about it. It is
                # reached only when the library has nothing gentler left to
                # give — a batch of three from a pool holding two gentle tasks
                # has to take its third from somewhere, and taking it from the
                # bottom of this order is the least bad way to do that.
                pair[1].effort > managed,
                pair[1].effort,
                pair[1].id not in completed,
                pair[1].tag not in successful_tags,
                pair[0],
            ),
        )
    elif all(template.id in seen for template in candidates):
        # Nothing new left to give. Rather than reshuffling the same tasks into
        # an arbitrary order, repeat what was working — see _repeat_successful.
        return _repeat_successful(
            candidates=candidates,
            recent=recent,
            level=level,
            mode=mode,
            wanted=wanted,
            rate=rate,
            managed=managed,
        )
    else:
        ranked = sorted(
            enumerate(candidates),
            key=lambda pair: (
                pair[1].id in seen,
                abs(pair[1].effort - target),
                # Among equally distant tasks, the harder one. Without this an
                # advancing batch would sit below the target as readily as
                # reach it.
                -pair[1].effort,
                pair[1].tag in recent_tags,
                pair[0],
            ),
        )

    chosen = [template for _, template in ranked[:wanted]]

    return Adaptation(
        level=level,
        mode=mode,
        direction=direction,
        completion_rate=rate,
        target_effort=target,
        managed_effort=managed,
        tasks=_batch(chosen, seen),
    )


def _repeat_successful(
    candidates: list[templates.TaskTemplate],
    recent: list[CompletionRecord],
    level: str,
    mode: str,
    wanted: int,
    rate: float | None,
    managed: int,
) -> Adaptation:
    """The fallback: repeat the most recently successful category.

    Reached when the user has already seen every task the library holds for
    their mode and level. The alternative is an empty batch, which reads on the
    screen as a plan that has quietly stopped — the one outcome this feature
    must not produce.

    The category, not the exact task: a tag they completed something in recently
    is the most defensible thing to offer when there is nothing new, and the
    gentlest task in that category comes first.
    """
    tag = _last_successful_tag(recent)

    # With no successful task anywhere in the window there is no category to
    # repeat, so the batch falls back to the gentlest tasks available rather
    # than to nothing. Someone in that position is not short of a challenge.
    #
    # The category comes first and the rest of the library tops the batch up
    # behind it, because a category can hold fewer tasks than a batch needs and
    # a short batch is the failure mode this whole function exists to avoid.
    ranked = sorted(
        enumerate(candidates),
        key=lambda pair: (pair[1].tag != tag, pair[1].effort, pair[0]),
    )

    chosen = [template for _, template in ranked[:wanted]]

    return Adaptation(
        level=level,
        mode=mode,
        direction=tuning.DIRECTION_REPEAT,
        completion_rate=rate,
        target_effort=min(template.effort for template in chosen),
        managed_effort=managed,
        tasks=_batch(chosen, seen={template.id for template in candidates}),
    )


def _batch(chosen: list[templates.TaskTemplate], seen: set[str | None]) -> list[AdaptedTask]:
    """Turn chosen templates into a dated batch."""
    return [
        AdaptedTask(
            template_id=template.id,
            title=template.title,
            description=template.description,
            tag=template.tag,
            # No assessment breakdown is in play here, so the template's own
            # first dimension stands rather than a ranking with nothing to rank
            # on. None where a task speaks to no dimension in particular.
            dimension=template.dimensions[0] if template.dimensions else None,
            effort=template.effort,
            day_offset=_day_for(index),
            repeated=template.id in seen,
        )
        for index, template in enumerate(chosen)
    ]


def _recent(history: list[CompletionRecord]) -> list[CompletionRecord]:
    """The tail of the history the rate is measured over, still oldest first."""
    return list(history[-tuning.HISTORY_WINDOW :])


def _completion_rate(recent: list[CompletionRecord]) -> float | None:
    """The share completed, or None when there is nothing to measure."""
    if not recent:
        return None

    return sum(1 for record in recent if record.completed) / len(recent)


def _direction(rate: float | None) -> str:
    """Which way the batch moves.

    No history means no evidence either way, which is the steady band rather
    than the reinforcing one: a new plan should offer new material, not repeat
    tasks its owner has never been given.
    """
    if rate is None:
        return tuning.DIRECTION_STEADY

    if rate >= tuning.STRONG_COMPLETION:
        return tuning.DIRECTION_ADVANCE

    if rate <= tuning.WEAK_COMPLETION:
        return tuning.DIRECTION_REINFORCE

    return tuning.DIRECTION_STEADY


def _managed_effort(recent: list[CompletionRecord], efforts: dict[str, int]) -> int:
    """The hardest thing the history shows they actually completed.

    Only completions count. A task someone was given and did not do says nothing
    about what they can manage, and counting it would let a plan escalate on the
    strength of tasks that were never done.
    """
    done = [
        efforts[record.template_id]
        for record in recent
        if record.completed and record.template_id in efforts
    ]

    return max(done, default=tuning.BASELINE_EFFORT)


def _target_effort(direction: str, managed: int, diary: DiarySignal | None) -> int:
    """The effort the batch aims at, clamped to the library's scale."""
    if direction == tuning.DIRECTION_ADVANCE:
        target = managed + 1
    elif direction == tuning.DIRECTION_REINFORCE:
        target = managed - 1
    else:
        target = managed

    target += _diary_adjustment(diary)

    return max(templates.EFFORT_MIN, min(templates.EFFORT_MAX, target))


def _diary_adjustment(diary: DiarySignal | None) -> int:
    """EXTENSION POINT — diary-informed adaptation, wired after TASK-014/015.

    Returns how many effort steps the diary should move the batch by. Zero
    today, and zero until the diary exists: there is nothing to read, and a
    guess would move real people's plans on invented evidence.

    Whatever eventually goes here must stay able to return a negative number and
    ought to be reluctant to return a positive one. A fortnight of low mood is a
    reason to ask less of someone even when their completion rate is high; a
    fortnight of good mood is not, on its own, a reason to ask more.
    """
    return 0


def _recent_tags(recent: list[CompletionRecord]) -> set[str | None]:
    """The tags of the last few tasks, whether or not they were completed.

    Not filtered to completions: a task someone ignored is still a task they
    were just shown, and offering the same category straight back is exactly
    what preferring variety is supposed to avoid.
    """
    return {record.tag for record in recent[-tuning.RECENT_TAG_WINDOW :] if record.tag}


def _last_successful_tag(recent: list[CompletionRecord]) -> str | None:
    """The category of the most recent task they actually completed."""
    for record in reversed(recent):
        if record.completed and record.tag:
            return record.tag

    return None


def _batch_size(level: str, count: int | None) -> int:
    """How many tasks this batch contains."""
    if count is None:
        return tuning.TASKS_PER_ADAPTATION[level]

    if count < 1:
        raise AdaptationError("A batch of fewer than one task is not an adaptation.")

    return count


def _day_for(index: int) -> int:
    """Spread the batch over the days ahead, at most MAX_TASKS_PER_DAY on each."""
    return (index // tuning.MAX_TASKS_PER_DAY) % tuning.BATCH_DAYS
