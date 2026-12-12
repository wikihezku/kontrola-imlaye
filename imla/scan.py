"""Scans pages: masks their wikitext, runs the checker and stores what it finds."""
from __future__ import annotations

import bz2
import json
import logging
import re
import xml.etree.ElementTree as ET
from typing import Iterable, Iterator

from . import fixes
from .checker import Checker
from .db import Store
from .mediawiki import Page, Wiki
from .wikitext import mask

log = logging.getLogger(__name__)

CONFIDENCE = {"low": 0, "medium": 1, "high": 2}
SHOWN_BEFORE = 90
SHOWN_AFTER = 70


def findings_for(page: Page, checker: Checker) -> list[dict]:
    """Rows for the findings table; words inside markup are left out, italics (often foreign words) count as low."""
    masked = mask(page.text)
    rows = []
    for f in checker.check(masked.text):
        start, length = f["start"], f["length"]
        if not masked.is_clean(start, length) or masked.touches_link(start, length):
            continue
        confidence = CONFIDENCE[f["confidence"]]
        reason = f["reason"]
        if masked.in_italic(start, length):
            confidence, reason = 0, "italic"
        raw = page.text[start:start + length]
        raw_before, raw_after = fixes.raw_context(page.text, start, length)
        rows.append(dict(
            start=start, length=length, word=f["word"], raw=raw, sentence_start=f["sentenceStart"],
            suggestions=json.dumps(f["suggestions"], ensure_ascii=False), confidence=confidence, reason=reason,
            before=_shown_before(masked, start), after=_shown_after(masked, start + length),
            raw_before=raw_before, raw_after=raw_after,
        ))
    return rows


def _shown_before(masked, start: int) -> str:
    line_start = masked.text.rfind("\n", 0, start) + 1
    text = masked.readable(max(line_start, start - SHOWN_BEFORE * 2), start).lstrip()
    if len(text) > SHOWN_BEFORE:
        cut = text[-SHOWN_BEFORE:]
        text = "…" + cut[cut.find(" ") + 1:] if " " in cut else "…" + cut
    return text


def _shown_after(masked, end: int) -> str:
    line_end = masked.text.find("\n", end)
    line_end = len(masked.text) if line_end < 0 else line_end
    text = masked.readable(end, min(line_end, end + SHOWN_AFTER * 2)).rstrip()
    if len(text) > SHOWN_AFTER:
        cut = text[:SHOWN_AFTER]
        text = (cut[:cut.rfind(" ")] if " " in cut else cut) + "…"
    return text


def scan_pages(pages: Iterable[Page], checker: Checker, store: Store) -> dict:
    counts = {"pages": 0, "findings": 0}
    for page in pages:
        rows = findings_for(page, checker)
        counts["findings"] += store.replace_page(page.page_id, page.title, page.revid, rows)
        counts["pages"] += 1
        if counts["pages"] % 100 == 0:
            log.info("scanned %d pages, %d findings", counts["pages"], counts["findings"])
    return counts


def fetch(wiki: Wiki, titles: Iterable[str]) -> Iterator[Page]:
    """Pages for titles, fetched 50 at a time."""
    batch: list[str] = []
    for title in titles:
        batch.append(title)
        if len(batch) == 50:
            yield from wiki.pages(titles=batch)
            batch = []
    if batch:
        yield from wiki.pages(titles=batch)


REDIRECT = re.compile(r"^\s*#", re.UNICODE)


def dump_pages(path: str, limit: int = 0) -> Iterator[Page]:
    """Articles (namespace 0, no redirects) from a pages-articles XML dump, plain or .bz2."""
    opener = bz2.open if path.endswith(".bz2") else open
    count = 0
    with opener(path, "rb") as stream:
        ns = ""
        for event, element in ET.iterparse(stream, events=("start", "end")):
            tag = element.tag.rsplit("}", 1)[-1]
            if event == "start" and tag == "mediawiki":
                ns = element.tag[:-len("mediawiki")]
            if event != "end" or tag != "page":
                continue
            if element.findtext(ns + "ns") == "0" and element.find(ns + "redirect") is None:
                rev = element.find(ns + "revision")
                text = rev.findtext(ns + "text") or ""
                if not REDIRECT.match(text):
                    yield Page(int(element.findtext(ns + "id")), element.findtext(ns + "title"),
                               int(rev.findtext(ns + "id")), rev.findtext(ns + "timestamp"), text)
                    count += 1
                    if limit and count >= limit:
                        return
            element.clear()
