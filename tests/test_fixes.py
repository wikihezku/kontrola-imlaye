import pytest

from imla.fixes import Fix, FixNotFound, apply, raw_context


def make(text, word, replacement, occurrence=0):
    start = -1
    for _ in range(occurrence + 1):
        start = text.index(word, start + 1)
    before, after = raw_context(text, start, len(word))
    return Fix(start, len(word), word, replacement, before, after)


def test_applies_several_fixes():
    text = "Ji dur ve tê dîtin. Kewirên zer û kewirên reş."
    fixes = [make(text, "dur", "dûr"), make(text, "kewirên", "kevirên")]
    assert apply(text, fixes) == "Ji dûr ve tê dîtin. Kewirên zer û kevirên reş."


def test_finds_the_word_after_text_was_added_before_it():
    text = "Ji dur ve tê dîtin."
    fix = make(text, "dur", "dûr")
    assert apply("Serî. " + text, [fix]) == "Serî. Ji dûr ve tê dîtin."


def test_refuses_when_the_word_is_gone_or_ambiguous():
    text = "Ji dur ve tê dîtin."
    fix = make(text, "dur", "dûr")
    with pytest.raises(FixNotFound):
        apply("Ji dûr ve tê dîtin.", [fix])
    with pytest.raises(FixNotFound):
        apply("Xeta. " + text + " " + text, [fix])
