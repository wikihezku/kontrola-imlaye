"""Masks wikitext so that only prose is checked, keeping every character at its offset."""
from __future__ import annotations

import re
from dataclasses import dataclass

import mwparserfromhell
from mwparserfromhell.nodes import ExternalLink, Heading, Tag, Text, Wikilink
from mwparserfromhell.wikicode import Wikicode

# Joins letters across it (bold marks, link brackets); the checker treats it as inside a word.
JOIN = "​"
# Separates words (templates, references, comments, entities).
GAP = " "

# Tags whose content is never prose to correct (quotes keep their original spelling).
SKIP_TAGS = {
    "ref", "references", "math", "chem", "ce", "code", "pre", "nowiki", "syntaxhighlight", "source",
    "gallery", "imagemap", "timeline", "score", "graph", "mapframe", "maplink", "templatedata",
    "templatestyles", "poem", "blockquote", "q", "hiero", "inputbox", "categorytree", "includeonly",
    "noinclude", "onlyinclude", "section", "kbd", "samp", "var", "tt", "abbr",
}

# Markup in a link title that names another namespace (files, categories, interwiki).
NAMESPACED = re.compile(r"^\s*:?[^:\[\]|]+:")


@dataclass
class Masked:
    """Wikitext with non-prose characters replaced; masked[i] is True for every replaced character."""

    source: str
    text: str
    masked: list[bool]
    italic: list[bool]
    linked: list[bool]

    def is_clean(self, start: int, length: int) -> bool:
        """True if the span holds only prose, so it can be replaced as plain text."""
        return not any(self.masked[start:start + length])

    def touches_link(self, start: int, length: int) -> bool:
        """True if a link without its own text sits right before or after the span ([[Roma]]yiyan)."""
        end = start + length
        return (start > 0 and self.linked[start - 1]) or (end < len(self.linked) and self.linked[end])

    def in_italic(self, start: int, length: int) -> bool:
        return any(self.italic[start:start + length])

    def readable(self, start: int, end: int) -> str:
        """The prose between two offsets as a reader sees it."""
        part = self.text[max(0, start):max(0, end)].replace(JOIN, "")
        return re.sub(r"\s+", " ", part)


def mask(wikitext: str) -> Masked:
    chars = list(wikitext)
    masked = [False] * len(chars)
    italic = [False] * len(chars)
    linked = [False] * len(chars)

    def hide(start: int, end: int, filler: str) -> None:
        for i in range(start, end):
            if chars[i] != "\n":
                chars[i] = filler
            masked[i] = True

    def walk(code: Wikicode, offset: int, in_italic: bool) -> None:
        pos = 0
        source = str(code)
        for node in code.nodes:
            text = str(node)
            start = offset + pos
            pos += len(text)
            visit(node, start, text, in_italic)
        assert pos == len(source)

    def children(node, start: int, text: str):
        """Each child Wikicode with its absolute offset, found in order in the node's text."""
        pos = 0
        for child in node.__children__():
            child_text = str(child)
            index = text.find(child_text, pos)
            if index < 0:
                return
            yield child, start + index
            pos = index + len(child_text)

    def visit(node, start: int, text: str, in_italic: bool) -> None:
        end = start + len(text)
        if isinstance(node, Text):
            if in_italic:
                for i in range(start, end):
                    italic[i] = True
            return
        if isinstance(node, Tag):
            name = str(node.tag).strip().lower()
            if name in SKIP_TAGS:
                hide(start, end, GAP)
                return
            markup = node.wiki_markup is not None and name in ("b", "i")
            hide(start, end, JOIN if markup else GAP)
            if node.self_closing:
                return
            contents = None
            for child, child_start in children(node, start, text):
                if child is node.contents:
                    contents = (child, child_start)
            if contents is not None:
                unhide(contents[1], contents[1] + len(str(contents[0])))
                walk(contents[0], contents[1], in_italic or name == "i")
            return
        if isinstance(node, Heading):
            hide(start, end, GAP)
            for child, child_start in children(node, start, text):
                unhide(child_start, child_start + len(str(child)))
                walk(child, child_start, in_italic)
            return
        if isinstance(node, Wikilink):
            hide(start, end, JOIN)
            title = str(node.title)
            if node.text is None or NAMESPACED.match(title):
                # [[Kurdistan]]: the title is the target, so it is not changed here.
                hide(start, end, GAP if NAMESPACED.match(title) else JOIN)
                for i in range(start, end):
                    linked[i] = True
                return
            for child, child_start in children(node, start, text):
                if child is node.text:
                    unhide(child_start, child_start + len(str(child)))
                    walk(child, child_start, in_italic)
            return
        if isinstance(node, ExternalLink):
            hide(start, end, GAP)
            if node.brackets and node.title is not None:
                for child, child_start in children(node, start, text):
                    if child is node.title:
                        unhide(child_start, child_start + len(str(child)))
                        walk(child, child_start, in_italic)
            return
        # Templates, arguments, comments, entities and anything else render as something else.
        hide(start, end, GAP)

    def unhide(start: int, end: int) -> None:
        for i in range(start, end):
            chars[i] = wikitext[i]
            masked[i] = False

    walk(mwparserfromhell.parse(wikitext, skip_style_tags=False), 0, False)
    return Masked(wikitext, "".join(chars), masked, italic, linked)
