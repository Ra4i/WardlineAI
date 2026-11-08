"""The soft crisis tier's effect on the prompt sent to Ollama.

Two things matter here:

* The soft tier adds the check-in line and NOTHING of the crisis response —
  no 112, no override. The full tier and CrisisKeywords keep those.
* It is appended AFTER the history, never put in the system prompt, so the
  cached prompt prefix is byte-identical to an ordinary turn. On these
  datasets most turns fall in the soft tier, so putting it in the prefix would
  throw Ollama's prompt-cache reuse away on nearly every turn.
"""

from app.chat_prompts import (
    CRISIS_SECTION,
    PARENT_CRISIS_SECTION,
    PARENT_SOFT_CRISIS_SECTION,
    SOFT_CRISIS_SECTION,
    UserContext,
    build_chat_system_prompt,
    soft_check_in_message,
)
from tests.fake_ollama import FakeOllama
from tests.test_chat_endpoint import chat, system_prompt


def sent_messages(fake: FakeOllama) -> list[dict[str, str]]:
    return fake.last_chat_body()["messages"]


def test_the_check_in_message_carries_the_soft_instruction():
    message = soft_check_in_message(None)

    assert message["content"] == SOFT_CRISIS_SECTION
    assert message["role"] == "system"


def test_a_parent_gets_the_parent_wording():
    message = soft_check_in_message(UserContext(mode="parent"))

    assert message["content"] == PARENT_SOFT_CRISIS_SECTION


def test_the_soft_instruction_answers_the_question_first_and_avoids_112():
    # Answer what was asked, then one gentle line, and point at the in-app
    # resources button — explicitly not at an emergency number.
    assert "Първо отговори" in SOFT_CRISIS_SECTION
    assert "ресурси" in SOFT_CRISIS_SECTION
    assert "Не споменавай 112" in SOFT_CRISIS_SECTION


def test_the_soft_tier_is_never_part_of_the_system_prompt():
    built = build_chat_system_prompt(context=None, summary=None, emotion_tag=None)

    assert SOFT_CRISIS_SECTION not in built
    assert PARENT_SOFT_CRISIS_SECTION not in built


def test_the_full_tier_still_gets_the_crisis_section_in_the_system_prompt():
    built = build_chat_system_prompt(context=None, summary=None, emotion_tag="crisis-risk")

    assert CRISIS_SECTION in built
    assert SOFT_CRISIS_SECTION not in built


def test_the_check_in_is_the_last_message_sent_to_ollama():
    fake = FakeOllama()

    assert chat(fake, softCrisis=True).status_code == 200

    messages = sent_messages(fake)

    assert messages[-1]["content"] == SOFT_CRISIS_SECTION
    # And the user's own message is still the one before it, so the model sees
    # what was asked and then what to do about it.
    assert messages[-2]["role"] == "user"


def test_the_cached_prefix_is_identical_with_and_without_the_check_in():
    ordinary, soft = FakeOllama(), FakeOllama()

    assert chat(ordinary).status_code == 200
    assert chat(soft, softCrisis=True).status_code == 200

    # The system prompt and the whole history must match exactly; only the
    # appended tail differs. That is what keeps Ollama's cache warm.
    assert system_prompt(soft) == system_prompt(ordinary)
    assert sent_messages(soft)[:-1] == sent_messages(ordinary)
    assert len(sent_messages(soft)) == len(sent_messages(ordinary)) + 1


def test_without_the_flag_nothing_is_appended():
    fake = FakeOllama()

    assert chat(fake).status_code == 200

    messages = sent_messages(fake)

    assert SOFT_CRISIS_SECTION not in messages[-1]["content"]
    assert messages[-1]["role"] == "user"


def test_a_full_crisis_turn_appends_no_check_in():
    fake = FakeOllama()

    assert chat(fake, emotionTag="crisis-risk").status_code == 200

    messages = sent_messages(fake)

    assert CRISIS_SECTION in messages[0]["content"]
    assert SOFT_CRISIS_SECTION not in messages[-1]["content"]


def test_the_parent_check_in_is_appended_for_a_parent():
    fake = FakeOllama()

    response = chat(fake, softCrisis=True, context={"mode": "parent"})

    assert response.status_code == 200
    assert sent_messages(fake)[-1]["content"] == PARENT_SOFT_CRISIS_SECTION
    assert PARENT_CRISIS_SECTION not in system_prompt(fake)
