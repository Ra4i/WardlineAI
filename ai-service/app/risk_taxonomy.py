"""The risk-assessment vocabulary every part of this service that talks about
a scored assessment shares: the six dimension names and the three risk
levels.

This is deliberately NOT where scoring itself lives any more. TASK-011's
rule-based scoring — the dimension weights, the answer scale, and the score
thresholds that turn a number into a level — moved to the C# backend's
WardlineAI.Api.Services.RiskAssessment.ScoringService, because it was never
AI: fixed weights and arithmetic a clinician can read are business logic, not
a model. What stays here is only the shared spelling of "which dimension" and
"which level", because plan_templates.py and adaptation_config.py still need
to talk about both — a plan is written for a level, and a task template is
tagged with the dimension it addresses — without needing to know anything
about how either was decided.

Kept dependency-free on purpose, the same principle app/emotion_labels.py
documents for itself: nothing here needs scikit-learn, joblib, or any other
heavy import, so nothing that only wants the vocabulary should be made to
install one.
"""

from typing import Final

# ---------------------------------------------------------------------------
# The six dimensions
# ---------------------------------------------------------------------------

# The wire spelling of each dimension, matching RiskDimensions in the C#
# backend and the ``dimension`` field on every stored answer.
SUBSTANCE_USE_FREQUENCY: Final[str] = "substance_use_frequency"
MENTAL_STATE: Final[str] = "mental_state"
FAMILY_ENVIRONMENT: Final[str] = "family_environment"
SCHOOL_PROBLEMS: Final[str] = "school_problems"
SOCIAL_CONTACTS: Final[str] = "social_contacts"
DEPRESSIVE_SYMPTOMS: Final[str] = "depressive_symptoms"

DIMENSIONS: Final[tuple[str, ...]] = (
    SUBSTANCE_USE_FREQUENCY,
    MENTAL_STATE,
    FAMILY_ENVIRONMENT,
    SCHOOL_PROBLEMS,
    SOCIAL_CONTACTS,
    DEPRESSIVE_SYMPTOMS,
)

# ---------------------------------------------------------------------------
# The three levels
# ---------------------------------------------------------------------------

LEVEL_LOW: Final[str] = "low"
LEVEL_MODERATE: Final[str] = "moderate"
LEVEL_HIGH: Final[str] = "high"

LEVELS: Final[tuple[str, ...]] = (LEVEL_LOW, LEVEL_MODERATE, LEVEL_HIGH)
