import json

from tests.conftest import PAGE_TEXT, finding_row
from tests.test_flow import decide, login_and_start

RENDERING = {"turkish": "uzak", "english": "far", "persian": "دور"}


def with_translations(app, limit: int) -> None:
    app.config["TRANSLATION_LIMIT"] = limit
    rows = [finding_row(PAGE_TEXT, "dur", ["dûr"]), finding_row(PAGE_TEXT, "kewirên", ["kevirên"])]
    for row in rows:
        suggestions = json.loads(row["suggestions"])
        suggestions[0]["translations"] = {"entry": suggestions[0]["word"], "items": [RENDERING]}
        row["suggestions"] = json.dumps(suggestions, ensure_ascii=False)
    app.extensions["imla.store"].replace_page(1, "Mêrdîn", 100, rows)


def test_translations_show_under_the_suggestion(client, fake_wiki, app):
    with_translations(app, 10)
    html = login_and_start(client).get_data(as_text=True)
    assert "<dt>Tirkî</dt>" in html and "uzak" in html and "far" in html and 'dir="rtl">دور<' in html
    # The Weqf's section comes before Wîkîferheng's, with English, Persian, then Turkish.
    assert html.index("Weqfa Mezopotamyayê") < html.index('class="definition"')
    assert html.index("<dt>Îngilîzî</dt>") < html.index("<dt>Farisî</dt>") < html.index("<dt>Tirkî</dt>")


def test_translations_stop_at_the_daily_limit(client, fake_wiki, app):
    with_translations(app, 1)
    first = login_and_start(client)
    assert "uzak" in first.get_data(as_text=True)
    assert "uzak" in client.get("/round").get_data(as_text=True)  # a reload is not counted again
    html = decide(client, first, "skip").get_data(as_text=True)
    assert "kewirên" in html and "uzak" not in html and "ji bo îro qediyan" in html
    rows = app.extensions["imla.store"].engine.connect().exec_driver_sql("select reader, count from lookups").all()
    assert len(rows) == 1 and rows[0][1] == 1 and "Hejar" not in rows[0][0]
