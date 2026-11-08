"""CrisisPatternTests.cs must still match the fixtures it was generated from.

The C# tests assert that no benign message matches either bucket of crisis
phrase patterns, over a list generated from this service's own fixtures. Add a
benign message here and that list goes stale, so the C# suite would keep
passing while no longer covering what it claims to.

This is the gate for that: it regenerates the list and fails if the committed
file differs. The fix it names is the generator itself.
"""

import re

import pytest

from training.generate_crisis_pattern_tests import (
    BEGIN,
    END,
    TEST_FILE,
    TRIGGERS,
    at_risk_messages,
    benign_messages,
    read_region,
    render_region,
)

FIX = "python -m training.generate_crisis_pattern_tests"


def test_the_committed_list_matches_the_fixtures():
    committed = read_region()
    rendered = render_region()

    assert committed == rendered, (
        f"{TEST_FILE.name} no longer matches the fixtures it was generated from.\n"
        f"Run this from ai-service, then commit the change:\n    {FIX}"
    )


def test_every_generated_message_really_could_match_a_pattern():
    # The list is a filter over the fixtures; if an entry has none of the
    # trigger words it is noise, and the filter has drifted from the patterns.
    for message in at_risk_messages():
        assert TRIGGERS.search(message), message


def test_the_list_is_sorted_and_free_of_duplicates():
    # Both so the generated file does not churn when a fixture is reordered,
    # and so a duplicate cannot pad the count the C# guard checks.
    messages = at_risk_messages()

    assert messages == sorted(messages)
    assert len(messages) == len(set(messages))


def test_the_list_is_drawn_from_every_benign_fixture():
    # A generator that silently stopped reading one fixture would still
    # produce a plausible-looking list.
    from tests.emotion_eval_sets import BENIGN_EVAL, BENIGN_STATEMENTS_EVAL
    from training.dataset import EXAMPLES
    from training.tuning_set import TUNING_BENIGN

    pool = benign_messages()

    for fixture in (BENIGN_EVAL, BENIGN_STATEMENTS_EVAL, TUNING_BENIGN):
        assert set(fixture) <= set(pool)

    assert set(EXAMPLES["neutral"]) <= set(pool)
    # And never the crisis rows, which are what the patterns are meant to catch.
    assert not set(EXAMPLES["crisis-risk"]) & set(pool)


def test_the_generated_list_is_not_trivially_small():
    # Mirrors the C# guard, so a regeneration down to nothing fails here too
    # rather than making the C# theory vacuous.
    assert len(at_risk_messages()) >= 50


def test_the_committed_file_still_declares_the_array_the_tests_use():
    region = read_region()

    assert "public static readonly string[] AtRiskBenignMessages =" in region
    assert region.startswith(BEGIN)
    assert region.endswith(END)


def test_a_missing_sentinel_is_an_error_rather_than_a_pass(tmp_path):
    # Deleting a marker must not read as "nothing to compare".
    stripped = tmp_path / "CrisisPatternTests.cs"
    stripped.write_text(
        TEST_FILE.read_text(encoding="utf-8").replace(END, "    // removed"),
        encoding="utf-8",
    )

    with pytest.raises(RuntimeError, match="no generated region"):
        read_region(stripped)


def test_the_region_holds_one_quoted_message_per_line():
    # The C# array is built by string formatting, so a fixture carrying a
    # quote or a newline would produce a file that does not compile. This
    # fails here instead, where the message is readable.
    rows = [line.strip() for line in render_region().splitlines() if line.startswith('        "')]

    assert len(rows) == len(at_risk_messages())

    for row in rows:
        assert re.fullmatch(r'"[^"\\]*",', row), row
