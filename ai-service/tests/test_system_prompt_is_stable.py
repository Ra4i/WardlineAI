"""The chat system prompt changes only for a full crisis.

Ollama reuses its cached prefix only while the prompt is unchanged, so every
non-crisis turn must build the same system prompt from the same inputs. The
soft crisis tier used to break that: it added an instruction here (and, in
another attempt, after the history). Both were dropped — BgGPT 4B followed
neither, and the appended one degraded the replies — so the soft check-in is
now fixed text the backend appends to the reply, and nothing about it reaches
this prompt.
"""

from app.chat_prompts import CRISIS_SECTION, PARENT_CRISIS_SECTION, build_chat_system_prompt
from tests.fake_ollama import FakeOllama
from tests.test_chat_endpoint import chat, system_prompt

CONTEXT = {"mode": "problem", "riskLevel": "moderate", "streakDays": 3}


def test_the_same_inputs_always_build_the_same_prompt():
    built = [
        build_chat_system_prompt(context=None, summary="Резюме.", emotion_tag="sad")
        for _ in range(5)
    ]

    assert len(set(built)) == 1


def test_the_prompt_is_identical_across_every_non_crisis_tag():
    built = {
        tag: build_chat_system_prompt(context=None, summary=None, emotion_tag=tag)
        for tag in ("neutral", "sad", "anxious", "angry", "hopeless", "hopeful", None)
    }

    # No emotion tag but crisis-risk may change the prompt.
    assert len(set(built.values())) == 1


def test_only_crisis_risk_adds_a_section():
    ordinary = build_chat_system_prompt(context=None, summary=None, emotion_tag="hopeless")
    crisis = build_chat_system_prompt(context=None, summary=None, emotion_tag="crisis-risk")

    assert CRISIS_SECTION in crisis
    assert CRISIS_SECTION not in ordinary
    assert crisis.startswith(ordinary)


def test_the_endpoint_sends_the_same_prompt_on_two_ordinary_turns():
    first, second = FakeOllama(), FakeOllama()

    assert chat(first, context=CONTEXT, emotionTag="neutral").status_code == 200
    assert chat(second, context=CONTEXT, emotionTag="sad").status_code == 200

    assert system_prompt(first) == system_prompt(second)


def test_an_unknown_extra_field_cannot_change_the_prompt():
    # The backend no longer sends softCrisis; an older one that still does
    # must not alter the prompt, because the field is gone.
    plain, extra = FakeOllama(), FakeOllama()

    assert chat(plain, context=CONTEXT).status_code == 200
    assert chat(extra, context=CONTEXT, softCrisis=True).status_code == 200

    assert system_prompt(extra) == system_prompt(plain)


def test_nothing_is_appended_after_the_history():
    fake = FakeOllama()

    assert chat(fake, context=CONTEXT, softCrisis=True).status_code == 200

    messages = fake.last_chat_body()["messages"]

    assert messages[0]["role"] == "system"
    assert messages[-1]["role"] == "user"
    assert PARENT_CRISIS_SECTION not in messages[-1]["content"]
