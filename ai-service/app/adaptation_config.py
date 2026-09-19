"""The one place daily task adaptation is tuned.

Every number that decides how a plan evolves lives here: how much history is
looked at, what counts as keeping up and what counts as falling behind, how many
tasks a day's batch contains, and how strongly the ranking prefers variety.
``app/adaptation.py`` holds the method and no magic numbers, so the rule a user
is actually subject to can be read off this file.

The bias this file encodes, stated once so it can be argued with: falling behind
never earns a harder list. Someone who missed four of five tasks is not
unmotivated, and answering that with more to do is how a plan becomes one more
thing they are failing at. The worst outcome adaptation can produce is a batch
that is too easy, and that is a deliberate choice.
"""

from typing import Final

from app import plan_templates as templates
from app import risk_taxonomy as taxonomy

# ---------------------------------------------------------------------------
# What "recent" means
# ---------------------------------------------------------------------------

# How many of the most recent tasks the completion rate is measured over.
#
# Roughly two weeks of a one-task-a-day plan. Short enough that a bad fortnight
# is not held against someone forever, long enough that one missed day does not
# move the plan.
HISTORY_WINDOW: Final[int] = 14

# How many of the most recent tasks count as "recently used" when ranking for
# variety. Smaller than the window on purpose: a tag is stale sooner than an
# outcome is.
RECENT_TAG_WINDOW: Final[int] = 5

# ---------------------------------------------------------------------------
# Keeping up, and falling behind
# ---------------------------------------------------------------------------

# The share of recent tasks completed that earns a harder, more varied batch.
#
# Not 1.0: a plan that only advances for someone who has never missed a day
# would never advance for anyone real.
STRONG_COMPLETION: Final[float] = 0.7

# At or below this, the next batch gets simpler and repeats what worked.
#
# The gap between the two thresholds is the steady band — same difficulty, new
# material — which is where most people should sit most of the time.
WEAK_COMPLETION: Final[float] = 0.4

# ---------------------------------------------------------------------------
# The directions a batch can take
# ---------------------------------------------------------------------------

# Harder and more varied: the person is keeping up.
DIRECTION_ADVANCE: Final[str] = "advance"

# New material at the difficulty they are already managing.
DIRECTION_STEADY: Final[str] = "steady"

# Simpler, and repeating what they actually completed.
DIRECTION_REINFORCE: Final[str] = "reinforce"

# The library has nothing left they have not already seen, so the most recently
# successful category comes round again. Reported separately from the three
# above because it is a fact about the library, not about the person.
DIRECTION_REPEAT: Final[str] = "repeat"

DIRECTIONS: Final[tuple[str, ...]] = (
    DIRECTION_ADVANCE,
    DIRECTION_STEADY,
    DIRECTION_REINFORCE,
    DIRECTION_REPEAT,
)

# ---------------------------------------------------------------------------
# How big a batch is
# ---------------------------------------------------------------------------

# How many tasks a single adaptation adds, by risk level.
#
# Smaller than a whole plan, because this runs every night: the plan grows a
# little each day rather than being replaced. High risk gets the fewest for the
# same reason it gets fewer tasks in the first place — least capacity for a wall
# of homework, not least need.
TASKS_PER_ADAPTATION: Final[dict[str, int]] = {
    taxonomy.LEVEL_LOW: 2,
    taxonomy.LEVEL_MODERATE: 3,
    taxonomy.LEVEL_HIGH: 2,
}

# At most this many of a batch's tasks land on one day, matching the plan's own
# rule so an adapted list reads like the original.
MAX_TASKS_PER_DAY: Final[int] = templates.MAX_TASKS_PER_DAY

# How many days a batch is spread over before wrapping. A batch is for the days
# just ahead, so this is short by design.
BATCH_DAYS: Final[int] = 3

# The effort assumed for someone with nothing completed yet — a new plan, or a
# fortnight of misses. The gentlest thing the library offers, never a guess that
# they can manage more.
BASELINE_EFFORT: Final[int] = templates.EFFORT_MIN
