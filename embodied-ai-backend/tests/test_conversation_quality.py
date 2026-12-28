"""Regression tests for grounding and ambiguous-input fixes found in the 2026-12-23 review."""
import json

import pytest

from app import create_app, rank_guide_reference


def _capture_model(monkeypatch, reply="A short reply."):
    calls = []

    class Upstream:
        def __enter__(self): return self
        def __exit__(self, *args): pass
        def raise_for_status(self): pass
        def iter_lines(self, chunk_size):
            yield json.dumps({"message": {"content": reply}}).encode()
            yield b'{"done":true}'

    def generate(url, **kwargs):
        calls.append(kwargs["json"])
        return Upstream()
    monkeypatch.setattr("app.requests.post", generate)
    return calls


def _ask(query, scenario, **extra):
    response = create_app({"TESTING": True}).test_client().post(
        "/chat/stream", json={"query": query, "scenario": scenario, **extra})
    return [json.loads(line) for line in response.data.splitlines()][-1]["result"]


def test_retriever_abstains_when_reference_only_shares_the_subject():
    # The opening-date reference does not answer what the building was used for; the events reference does.
    assert rank_guide_reference("What was the Colosseum used for?", "ancient_rome")[0] == "colosseum_events"
    assert rank_guide_reference("Who built the Colosseum walls?", "ancient_rome")[0] != "colosseum_opening"
    assert rank_guide_reference("When did the Colosseum open?", "ancient_rome")[0] == "colosseum_opening"
    assert rank_guide_reference("Compare mass with weight.", "classroom")[0] == "mass_weight"


def test_every_held_out_retriever_example_still_matches_its_topic():
    from pathlib import Path
    examples = json.loads((Path(__file__).resolve().parents[2] / "Tools" / "guide_retriever_examples.json").read_text(encoding="utf-8"))
    misses = [(key, q) for key, topic in examples.items() for q in topic["held_out"]
              if rank_guide_reference(q, topic["scenarios"][0])[0] != key]
    # Two held-out questions were already unmatched before the coverage rule.
    assert len(misses) <= 2, misses


@pytest.mark.parametrize("scenario, expected", [
    ("cafe", "Karak chai (Rs 250)"),
    ("museum", "Terracotta Warrior late third century BCE"),
    ("general_assistant", "never a real-world place"),
])
def test_world_facts_ground_the_model_prompt(monkeypatch, scenario, expected):
    calls = _capture_model(monkeypatch)
    _ask("I wonder what is around here today", scenario)
    system = calls[0]["messages"][0]["content"]
    assert expected in system
    assert "do not assume it refers to an exhibit" in system


def test_bare_pronoun_asks_for_clarification_without_the_model(monkeypatch):
    calls = _capture_model(monkeypatch)
    result = _ask("It", "museum", speaker_id="orion")
    assert calls == []
    assert result["response_source"] == "local-clarify"
    assert result["response"].startswith("Could you tell me a little more")


def test_single_word_is_rephrased_to_explain_or_disambiguate(monkeypatch):
    calls = _capture_model(monkeypatch)
    _ask("bank", "general_assistant")
    content = calls[0]["messages"][-1]["content"]
    assert 'typed only the word "bank"' in content
    assert "ordinary everyday meaning" in content


@pytest.mark.parametrize("word", ["okay", "wow", "sure"])
def test_conversational_word_is_not_rephrased(monkeypatch, word):
    calls = _capture_model(monkeypatch)
    _ask(word, "museum")
    # The visitor's message carries the notes first, then their own words unchanged.
    assert calls[0]["messages"][-1]["content"].split("Visitor asks: ")[-1] == word


def test_open_request_becomes_an_explicit_fact_request(monkeypatch):
    calls = _capture_model(monkeypatch)
    result = _ask("Tell me something interesting.", "ancient_rome")
    content = calls[0]["messages"][-1]["content"].split("Visitor asks: ")[-1]
    assert content.startswith("Share one accurate, interesting fact about ancient Rome in one or two sentences.")
    # Grounded in one of the curated Rome references rather than improvised.
    from app import guide_retriever
    rome = [t["reference"] for t in guide_retriever()["topics"].values() if "ancient_rome" in t["scenarios"]]
    assert any(content.endswith("Base it on this verified fact: " + reference) for reference in rome)
    assert result["response_source"] == "ollama"


def test_where_should_i_go_first_names_the_real_destinations(monkeypatch):
    calls = _capture_model(monkeypatch)
    result = _ask("Where should I go first?", "general_assistant")
    assert calls == []
    assert result["response_source"] == "local-guidance"
    for place in ("Café", "Classroom", "Ancient Rome", "Museum"):
        assert place in result["response"]


def test_system_prompt_stays_identical_so_the_model_can_reuse_it(monkeypatch):
    # Ollama reuses its saved reading of the system message only if it is byte-identical,
    # so per-question data (notes, world state) must travel in the visitor's message.
    calls = _capture_model(monkeypatch)
    _ask("I wonder about Roman bread today", "ancient_rome", speaker_id="aurelius",
         world_context="nearest named area=Roman market stall; visitor position=(1.0, 0.0, 2.0)")
    _ask("I wonder about the arena crowds", "ancient_rome", speaker_id="aurelius",
         world_context="nearest named area=Arena entrance; visitor position=(9.0, 0.0, 7.0)")
    first, second = (call["messages"][0]["content"] for call in calls[:2])
    assert first == second
    assert "Roman market stall" not in first and "Roman market stall" in calls[0]["messages"][-1]["content"]


def test_world_state_is_cut_to_what_changes_an_answer():
    from app import compact_world_state
    raw = ("Memory policy: this app session only. This speaker's last four exchanges: none Actual scene=Cafestore; "
           "nearest named area=Quiet table; visitor position=(1.2, 0.0, 3.4); available local walk destinations=A, B, C; "
           "active learning exhibit=none; optional visual aids=disabled; use verbal explanations; simulated cafe order=1 Karak chai; "
           "Only completed execution confirms arrival.")
    compact = compact_world_state(raw)
    assert compact == "near: Quiet table; café order: 1 Karak chai; pictures are switched off"
