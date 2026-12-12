import json

import pytest

from imla import create_app
from imla.mediawiki import Page

PAGE_TEXT = (
    "'''Mêrdîn''' bajarek e li [[Kurdistan]]ê. Ji dur ve tê dîtin.\n"
    "Xaniyên bajêr bi kewirên zer hatine çêkirin.<ref>dur</ref>\n"
)


def finding_row(text: str, word: str, suggestions: list[str], confidence: int = 2) -> dict:
    start = text.index(word)
    return dict(
        start=start, length=len(word), word=word, raw=word, sentence_start=False,
        suggestions=json.dumps([{"word": s, "meaning": {"lemma": s, "pos": "Nav", "text": "test"}} for s in suggestions]),
        confidence=confidence, reason="marks", before=text[max(0, start - 20):start], after=text[start + len(word):start + len(word) + 20],
        raw_before=text[max(0, start - 30):start], raw_after=text[start + len(word):start + len(word) + 30],
    )


class FakeWiki:
    """Stands in for the Action API: one page, edits kept in memory."""

    def __init__(self, text: str = PAGE_TEXT):
        self.page_obj = Page(1, "Mêrdîn", 100, "2026-12-01T00:00:00Z", text)
        self.edits: list[dict] = []
        self.conflict = False

    def page(self, page_id):
        return self.page_obj

    def pages(self, titles=None, pageids=None):
        return [self.page_obj]

    def edit(self, page, text, summary, tags=""):
        from imla.mediawiki import EditConflict
        if self.conflict:
            raise EditConflict("editconflict")
        self.edits.append(dict(text=text, summary=summary, tags=tags, baserevid=page.revid))
        return 101


@pytest.fixture
def fake_wiki(monkeypatch):
    wiki = FakeWiki()
    monkeypatch.setattr("imla.views.wiki", lambda: wiki)
    return wiki


@pytest.fixture
def app(tmp_path):
    app = create_app(dict(DATABASE_URL=f"sqlite:///{tmp_path / 'test.sqlite'}", SECRET_KEY="test", DEV_LOGIN=True,
                          SESSION_COOKIE_SECURE=False, TESTING=True, EDIT_TAG=""))
    store = app.extensions["imla.store"]
    store.replace_page(1, "Mêrdîn", 100, [
        finding_row(PAGE_TEXT, "dur", ["dûr", "dor"]),
        finding_row(PAGE_TEXT, "kewirên", ["kevirên", "keviran"]),
    ])
    return app


@pytest.fixture
def client(app):
    return app.test_client()
