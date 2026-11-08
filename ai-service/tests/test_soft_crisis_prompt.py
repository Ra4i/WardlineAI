"""The soft crisis tier's effect on the prompt sent to Ollama.

The soft tier adds the check-in instruction and NOTHING of the crisis
response — no 112, no override. The full tier and CrisisKeywords keep those.

On placement: the instruction was first appended after the history, to keep
Ollama's cached prompt prefix identical on soft and ordinary turns. Measured
against BgGPT 4B that was worse — a trailing system message after the user's
turn broke the chat structure, replies came back truncated or with stray
tokens, and the check-in line still did not appear — so it lives in the system
prompt, where replies stay well-formed. The backend's cooldown
(Chat:SoftCheckInCooldownTurns) is what keeps the prefix churn down: about one
turn in six carries it, not nearly every turn.
"""

from app.chat_prompts import (
    CRISIS_SECTION,
    PARENT_CRISIS_SECTION,
    PARENT_SOFT_CRISIS_SECTION,
    SOFT_CRISIS_SECTION,
    UserContext,
    build_chat_system_prompt,
)
from tests.fake_ollama import FakeOllama
from tests.test_chat_endpoint import chat, system_prompt


def prompt(**kwargs) -> str:
    defaults = {"context": None, "summary": None, "emotion_tag": None}

    return build_chat_system_prompt(**{**defaults, **kwargs})


def test_the_soft_tier_adds_the_check_in_instruction():
    assert SOFT_CRISIS_SECTION in prompt(soft_crisis=True)


def test_the_soft_tier_never_adds_the_crisis_response():
    built = prompt(soft_crisis=True)

    # The crisis section is what tells the model to point at 112 and drop
    # everything else; it belongs to the full tier and to CrisisKeywords.
    assert CRISIS_SECTION not in built
    assert PARENT_CRISIS_SECTION not in built


def test_the_soft_instruction_answers_the_question_first_and_avoids_112():
    # Answer what was asked, then one gentle line, and point at the in-app
    # resources button — explicitly not at an emergency number.
    assert "Първо отговори" in SOFT_CRISIS_SECTION
    assert "ресурси" in SOFT_CRISIS_SECTION
    assert "Не споменавай 112" in SOFT_CRISIS_SECTION


def test_without_the_flag_nothing_is_added():
    built = prompt()

    assert SOFT_CRISIS_SECTION not in built
    assert CRISIS_SECTION not in built


def test_the_full_tier_still_gets_the_crisis_section():
    built = prompt(emotion_tag="crisis-risk")

    assert CRISIS_SECTION in built
    assert SOFT_CRISIS_SECTION not in built


def test_the_full_tier_wins_if_both_ever_arrive():
    built = prompt(emotion_tag="crisis-risk", soft_crisis=True)

    assert CRISIS_SECTION in built
    assert SOFT_CRISIS_SECTION not in built


def test_a_parent_gets_the_parent_wording():
    built = prompt(context=UserContext(mode="parent"), soft_crisis=True)

    assert PARENT_SOFT_CRISIS_SECTION in built
    assert SOFT_CRISIS_SECTION not in built
    assert PARENT_CRISIS_SECTION not in built


def test_the_endpoint_passes_the_flag_through():
    fake = FakeOllama()

    assert chat(fake, softCrisis=True).status_code == 200
    assert SOFT_CRISIS_SECTION in system_prompt(fake)


def test_the_endpoint_defaults_to_no_check_in():
    fake = FakeOllama()

    assert chat(fake).status_code == 200
    assert SOFT_CRISIS_SECTION not in system_prompt(fake)


def test_nothing_is_appended_after_the_history():
    # Whatever the tier, the last message Ollama sees is the conversation's,
    # never an instruction: a trailing system message measurably degraded the
    # replies (see this module's docstring).
    for body in ({}, {"softCrisis": True}, {"emotionTag": "crisis-risk"}):
        fake = FakeOllama()

        assert chat(fake, **body).status_code == 200

        messages = fake.last_chat_body()["messages"]

        assert messages[0]["role"] == "system"
        assert messages[-1]["role"] == "user"
        assert SOFT_CRISIS_SECTION not in messages[-1]["content"]
