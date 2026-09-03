"""The one place risk scoring is tuned.

Every number the scoring method uses lives here: the answer scale, the weight of
each dimension, and the thresholds that turn a score into a level. Nothing in
``app/scoring.py`` hardcodes a magic number, so a clinician reviewing the method
reads this file and nothing else.

Changing anything here changes how future assessments score. Stored assessments
are not rescored automatically, so a change is a decision about what "moderate"
means from now on.
"""

from typing import Final

# ---------------------------------------------------------------------------
# The answer scale
# ---------------------------------------------------------------------------

# Every question in the bank offers options valued 0..3, ordered from least to
# most concerning, and the backend validates a submitted value against the
# options it actually offered before storing it.
#
# This is the one coupling between the bank and the scorer: a question added
# with a wider scale must be reflected here, or its answers would be scored
# against the wrong maximum. Rather than let that pass silently, an answer
# outside the range is rejected (see scoring.score_answers).
ANSWER_SCALE_MIN: Final[int] = 0
ANSWER_SCALE_MAX: Final[int] = 3

# ---------------------------------------------------------------------------
# The six dimensions and what each is worth
# ---------------------------------------------------------------------------

# The wire spelling of each dimension, matching RiskDimensions in the C# backend
# and the ``dimension`` field on every stored answer.
SUBSTANCE_USE_FREQUENCY: Final[str] = "substance_use_frequency"
MENTAL_STATE: Final[str] = "mental_state"
FAMILY_ENVIRONMENT: Final[str] = "family_environment"
SCHOOL_PROBLEMS: Final[str] = "school_problems"
SOCIAL_CONTACTS: Final[str] = "social_contacts"
DEPRESSIVE_SYMPTOMS: Final[str] = "depressive_symptoms"

# How much each dimension contributes to the overall score, as a share of 1.0.
#
# The reasoning, so it can be argued with rather than guessed at:
#   - Frequency of use is the heaviest single signal: it is the behaviour the
#     assessment exists to measure, not a correlate of it.
#   - Depressive symptoms and mental state come next. They carry the risk that
#     makes intervention urgent rather than merely advisable, and they are
#     weighted separately because one describes a persistent state and the other
#     a current one.
#   - Family environment, school problems and social contacts are context. They
#     shape how much support a young person has, but on their own they describe
#     circumstances rather than harm, so no one of them can dominate a score.
DIMENSION_WEIGHTS: Final[dict[str, float]] = {
    SUBSTANCE_USE_FREQUENCY: 0.30,
    DEPRESSIVE_SYMPTOMS: 0.20,
    MENTAL_STATE: 0.18,
    FAMILY_ENVIRONMENT: 0.12,
    SCHOOL_PROBLEMS: 0.10,
    SOCIAL_CONTACTS: 0.10,
}

# ---------------------------------------------------------------------------
# The score and its levels
# ---------------------------------------------------------------------------

# Scores are reported on 0..100 — a percentage of the worst possible answer set,
# not a count of points, so the range does not move when the bank grows.
SCORE_MIN: Final[int] = 0
SCORE_MAX: Final[int] = 100

LEVEL_LOW: Final[str] = "low"
LEVEL_MODERATE: Final[str] = "moderate"
LEVEL_HIGH: Final[str] = "high"

# The lowest score that earns each level, checked from the top down.
#
# The bands are deliberately not equal thirds. A young person answering the
# second option on most questions lands around 33 and should already read as
# moderate rather than low: the cost of over-referring here is a conversation,
# and the cost of under-referring is missing someone.
LEVEL_THRESHOLDS: Final[tuple[tuple[int, str], ...]] = (
    (60, LEVEL_HIGH),
    (30, LEVEL_MODERATE),
    (SCORE_MIN, LEVEL_LOW),
)

LEVELS: Final[tuple[str, ...]] = (LEVEL_LOW, LEVEL_MODERATE, LEVEL_HIGH)
