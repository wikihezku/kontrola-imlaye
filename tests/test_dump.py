from pathlib import Path

from imla.scan import dump_pages


def test_dump_reads_articles_without_redirects():
    pages = list(dump_pages(str(Path(__file__).parent / "fixtures" / "sample-dump.xml")))
    assert [p.title for p in pages] == ["Çemê Dîcleyê", "Kulîlka berfê"]
    assert pages[0].page_id == 11 and pages[0].revid == 1001 and "<ref>" in pages[0].text
