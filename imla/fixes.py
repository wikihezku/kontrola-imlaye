"""Applies chosen corrections to the current wikitext of a page."""
from __future__ import annotations

from dataclasses import dataclass

CONTEXT = 30


@dataclass
class Fix:
    start: int
    length: int
    word: str
    replacement: str
    raw_before: str
    raw_after: str


class FixNotFound(Exception):
    """A word could not be found in the current text, so nothing was changed."""


def locate(text: str, fix: Fix) -> int:
    """Offset of the word in the text: where the scan found it, else the one place with the same surroundings."""
    if text[fix.start:fix.start + fix.length] == fix.word and _fits(text, fix.start, fix):
        return fix.start
    places = []
    index = text.find(fix.word)
    while index >= 0:
        if _fits(text, index, fix):
            places.append(index)
        index = text.find(fix.word, index + 1)
    if len(places) != 1:
        raise FixNotFound(fix.word)
    return places[0]


def _fits(text: str, index: int, fix: Fix) -> bool:
    before = text[max(0, index - len(fix.raw_before)):index]
    after = text[index + len(fix.word):index + len(fix.word) + len(fix.raw_after)]
    return before == fix.raw_before and after == fix.raw_after


def apply(text: str, fixes: list[Fix]) -> str:
    """The text with every fix made; raises FixNotFound if any word moved or changed."""
    placed = sorted(((locate(text, f), f) for f in fixes), key=lambda p: p[0], reverse=True)
    last = len(text) + 1
    for index, fix in placed:
        if index + len(fix.word) > last:
            raise FixNotFound(fix.word)
        text = text[:index] + fix.replacement + text[index + len(fix.word):]
        last = index
    return text


def raw_context(text: str, start: int, length: int) -> tuple[str, str]:
    return text[max(0, start - CONTEXT):start], text[start + length:start + length + CONTEXT]
