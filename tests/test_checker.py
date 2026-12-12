"""Runs the real .NET checker when it is built (dotnet build checker/Imla.Checker)."""
import json
import shutil
from pathlib import Path

import pytest

from imla.checker import ROOT, Checker, CheckerError
from imla.mediawiki import Page
from imla.scan import findings_for

BUILT = ROOT / "checker" / "Imla.Checker" / "bin" / "Release" / "net8.0" / "imla-checker.dll"
DATA = ROOT / "engine" / "data"

pytestmark = pytest.mark.skipif(not (BUILT.exists() and shutil.which("dotnet") and DATA.exists()),
                                reason="checker not built")


def test_findings_for_a_page():
    text = "'''Çem''' ber bi başur ve diherike. Navê wê ''Homo sapiens'' e.<ref>başur</ref>\n{{Şablon|başur}}"
    with Checker(["dotnet", str(BUILT), "--data", str(DATA)]) as checker:
        rows = findings_for(Page(1, "Çem", 1, "", text), checker)
    words = [(r["word"], r["start"]) for r in rows]
    assert ("başur", text.index("başur")) in words
    assert len([w for w, _ in words if w == "başur"]) == 1
    row = next(r for r in rows if r["word"] == "başur")
    assert row["confidence"] == 2 and row["before"].endswith("ber bi ") and row["after"].startswith(" ve")


def test_scan_a_dump(tmp_path):
    from imla.db import Store
    from imla.scan import dump_pages, scan_pages
    store = Store(f"sqlite:///{tmp_path / 'scan.sqlite'}")
    store.create()
    with Checker(["dotnet", str(BUILT), "--data", str(DATA)]) as checker:
        counts = scan_pages(dump_pages(str(Path(__file__).parent / "fixtures" / "sample-dump.xml")), checker, store)
    assert counts["pages"] == 2
    assert store.open_count(1) >= 5


WEQF_SAMPLE = Path(__file__).parent / "fixtures" / "weqf-sample"


def test_weqf_folder_is_used():
    with Checker(["dotnet", str(BUILT), "--data", str(DATA), "--weqf", str(WEQF_SAMPLE)]) as checker:
        assert checker.source == "mezopotamya"
        rows = findings_for(Page(1, "Pirtûk", 1, "", "Min '''kitab''' dît."), checker)
    assert [(r["word"], r["confidence"]) for r in rows] == [("kitab", 2)]
    translations = json.loads(rows[0]["suggestions"])[0]["translations"]
    assert translations["entry"] == "kitêb" and translations["items"][0] == {"turkish": "kitap", "english": "book", "persian": "کتاب"}


def test_iy_spelling_is_left_alone_by_default():
    with Checker(["dotnet", str(BUILT), "--data", str(DATA), "--weqf", str(WEQF_SAMPLE)]) as checker:
        rows = findings_for(Page(1, "Partî", 1, "", "Min partiyê dît."), checker)
    assert rows == []
    with Checker(["dotnet", str(BUILT), "--data", str(DATA), "--weqf", str(WEQF_SAMPLE), "--rules-off", "none"]) as checker:
        rows = findings_for(Page(1, "Partî", 1, "", "Min partiyê dît."), checker)
    assert [r["word"] for r in rows] == ["partiyê"]


def test_missing_weqf_folder_stops_the_checker(tmp_path):
    checker = Checker(["dotnet", str(BUILT), "--data", str(DATA), "--weqf", str(tmp_path)])
    with pytest.raises(CheckerError, match="exit code 2"):
        checker.start()
