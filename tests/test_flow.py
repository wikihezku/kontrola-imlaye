import re

from tests.conftest import PAGE_TEXT


def csrf(response) -> str:
    return re.search(r'name="csrf" value="([^"]+)"', response.get_data(as_text=True)).group(1)


def login_and_start(client, size=10):
    client.get("/login?name=Hejar")
    page = client.get("/")
    assert "Hejar" in page.get_data(as_text=True)
    return client.post("/round", data={"csrf": csrf(page), "size": size}, follow_redirects=True)


def decide(client, response, action, **extra):
    html = response.get_data(as_text=True)
    finding_id = re.search(r'name="id" value="(\d+)"', html).group(1)
    data = {"csrf": csrf(response), "id": finding_id, "action": action}
    data.update(extra)
    return client.post("/round/decide", data=data, follow_redirects=True)


def review(client, response, action="save"):
    html = response.get_data(as_text=True)
    assert "Guhartinên vê rûpelê" in html
    return client.post("/round/review", data={"csrf": csrf(response), "action": action}, follow_redirects=True)


def test_start_screen_signed_out(client, app):
    app.config["DEV_LOGIN"] = False
    html = client.get("/").get_data(as_text=True)
    assert "Bi hesabê Wîkîpediyayê têkeve" in html


def test_start_screen_in_trial_mode(client, app):
    app.config["DRY_RUN"] = True
    html = client.get("/").get_data(as_text=True)
    assert "Bê hesab biceribîne" in html and "Guhertoya ceribandinê" in html
    assert "Bi hesabê Wîkîpediyayê têkeve" not in html


def test_post_without_csrf_is_refused(client):
    client.get("/login")
    assert client.post("/round", data={"size": 10}).status_code == 400


def test_round_saves_one_edit_per_page(client, fake_wiki, app):
    first = login_and_start(client)
    html = first.get_data(as_text=True)
    assert "Ne di ferhengê de" in html and ">dur<" in html and "dûr" in html
    second = decide(client, first, "change", instead="dûr", pick="dûr")
    assert "kewirên" in second.get_data(as_text=True)
    # No JavaScript: the box keeps the first suggestion and the second one is picked.
    check = decide(client, second, "change", instead="kevirên", pick="keviran")
    html = check.get_data(as_text=True)
    assert "Qeyd bike" in html and "Qeyd neke" in html and "keviran" in html
    assert fake_wiki.edits == []
    saved = review(client, check)
    html = saved.get_data(as_text=True)
    assert "Hat qeydkirin" in html and "Rastkirina îmlayê: 2 kelîme (Kontrola Îmlayê)" in html
    assert len(fake_wiki.edits) == 1
    edit = fake_wiki.edits[0]
    assert edit["baserevid"] == 100
    assert "Ji dûr ve" in edit["text"] and "bi keviran zer" in edit["text"]
    assert "<ref>dur</ref>" in edit["text"]
    done = client.post("/round/continue", data={"csrf": csrf(saved)}, follow_redirects=True)
    html = done.get_data(as_text=True)
    assert "Lîste qediya, spas!" in html
    stats = app.extensions["imla.store"].stats()
    assert stats["findings"] == {"fixed": 2}
    assert stats["decisions"] == {"fixed": 2}


def test_skip_and_correct_save_nothing(client, fake_wiki, app):
    first = login_and_start(client)
    second = decide(client, first, "skip")
    done = decide(client, second, "correct")
    assert "Lîste qediya, spas!" in done.get_data(as_text=True)
    assert fake_wiki.edits == []
    assert app.extensions["imla.store"].stats()["decisions"] == {"skip": 1, "correct": 1}


def test_changed_page_shows_error_and_can_be_skipped(client, fake_wiki, app):
    first = login_and_start(client)
    fake_wiki.page_obj.text = PAGE_TEXT.replace("Ji dur ve", "Ji dûr ve")
    second = decide(client, first, "change", instead="dûr")
    error = review(client, decide(client, second, "change", instead="kevirên"))
    assert "Rûpel piştî kontrolê hatiye guhartin" in error.get_data(as_text=True)
    assert fake_wiki.edits == []
    done = client.post("/round/continue", data={"csrf": csrf(error)}, follow_redirects=True)
    assert "Lîste qediya, spas!" in done.get_data(as_text=True)
    assert app.extensions["imla.store"].stats()["findings"] == {"open": 2}


def test_rescan_keeps_words_marked_correct(app):
    from tests.conftest import finding_row
    store = app.extensions["imla.store"]
    item = store.finding(1)
    store.decide(item, "correct")
    added = store.replace_page(1, "Mêrdîn", 102, [finding_row(PAGE_TEXT, "dur", ["dûr"]), finding_row(PAGE_TEXT, "kewirên", ["kevirên"])])
    assert added == 1


def test_round_leaves_out_words_already_fixed_on_the_wiki(client, fake_wiki, app):
    fake_wiki.page_obj.text = PAGE_TEXT.replace("Ji dur ve", "Ji dûr ve")
    first = login_and_start(client)
    html = first.get_data(as_text=True)
    assert "kewirên" in html and "1 / 1" in html
    assert app.extensions["imla.store"].stats()["findings"] == {"open": 1, "stale": 1}


def test_dry_run_sends_no_edit_and_stores_no_decisions(client, fake_wiki, app):
    app.config["DRY_RUN"] = True
    first = login_and_start(client)
    second = decide(client, first, "change", instead="dûr", pick="dûr")
    saved = review(client, decide(client, second, "correct"))
    assert "Ceribandin: guhartin ne hat qeydkirin" in saved.get_data(as_text=True)
    assert fake_wiki.edits == []
    stats = app.extensions["imla.store"].stats()
    assert stats["decisions"] == {}
    assert stats["findings"] == {"open": 2}


def test_theme_switch_sets_cookie_and_marks_the_page(client):
    page = client.get("/")
    response = client.post("/theme", data={"csrf": csrf(page), "theme": "dark", "next": "/"})
    assert response.status_code == 302 and "imla_theme=dark" in response.headers["Set-Cookie"]
    assert 'data-theme="dark"' in client.get("/").get_data(as_text=True)


def test_theme_switch_only_goes_back_to_this_site(client):
    page = client.get("/")
    response = client.post("/theme", data={"csrf": csrf(page), "theme": "light", "next": "//example.org/"})
    assert response.headers["Location"] == "/"


def test_signed_in_start_skips_the_intro_and_resumes_a_round(client, fake_wiki):
    client.get("/login?name=Hejar")
    html = client.get("/").get_data(as_text=True)
    assert "Beşdariyên te" in html and "Meqaleyên Wîkîpediyayê ji bo" not in html
    first = login_and_start(client)
    assert "1 / 2" in first.get_data(as_text=True)
    assert client.get("/").headers["Location"].endswith("/round")


def test_contributions_count_saved_words_and_decisions(client, fake_wiki, app):
    first = login_and_start(client)
    second = decide(client, first, "change", instead="dûr")
    saved = review(client, decide(client, second, "correct"))
    done = client.post("/round/continue", data={"csrf": csrf(saved)}, follow_redirects=True)
    html = done.get_data(as_text=True)
    assert "Lîste qediya, spas!" in html and "Beşdariyên te" in html
    from sqlalchemy import text
    store = app.extensions["imla.store"]
    with store.engine.connect() as conn:
        reader = conn.execute(text("select reader from activity")).scalar_one()
    assert "Hejar" not in reader
    assert list(store.activity_by_day(reader).values()) == [{"fixed": 1, "pages": 1, "correct": 1, "skipped": 0}]


def test_ending_a_round_offers_words_already_changed(client, fake_wiki):
    first = login_and_start(client)
    decide(client, first, "change", instead="dûr")
    page = client.get("/round")
    check = client.post("/round/end", data={"csrf": csrf(page)}, follow_redirects=True)
    assert fake_wiki.edits == []
    saved = review(client, check)
    assert "Hat qeydkirin" in saved.get_data(as_text=True)
    assert len(fake_wiki.edits) == 1 and "Ji dûr ve" in fake_wiki.edits[0]["text"]


def test_not_saving_leaves_the_page_and_reopens_its_words(client, fake_wiki, app):
    first = login_and_start(client)
    second = decide(client, first, "change", instead="dûr")
    done = review(client, decide(client, second, "change", instead="kevirên"), "discard")
    assert "Lîste qediya, spas!" in done.get_data(as_text=True)
    assert fake_wiki.edits == []
    stats = app.extensions["imla.store"].stats()
    assert stats["findings"] == {"open": 2} and stats["decisions"] == {"not-saved": 2}
    assert client.get("/").status_code == 200


def test_dry_run_keeps_contributions_in_the_session(client, fake_wiki, app):
    app.config["DRY_RUN"] = True
    first = login_and_start(client)
    second = decide(client, first, "change", instead="dûr")
    saved = review(client, decide(client, second, "skip"))
    client.post("/round/continue", data={"csrf": csrf(saved)})
    html = client.get("/").get_data(as_text=True)
    assert "Di ceribandinê de ev hejmar" in html and '<span class="total-n">1</span>' in html
    from sqlalchemy import text
    with app.extensions["imla.store"].engine.connect() as conn:
        assert conn.execute(text("select count(*) from activity")).scalar() == 0


def test_endless_list_loads_the_next_batch(client, fake_wiki, app, monkeypatch):
    from imla import views
    monkeypatch.setattr(views, "BATCH", 1)
    first = login_and_start(client, size=0)
    html = first.get_data(as_text=True)
    assert "1 / ∞" in html and "Lîsteyê biqedîne" in html
    second = decide(client, first, "skip")
    # The first batch is done; the next word comes without an end screen.
    html = second.get_data(as_text=True)
    assert "2 / ∞" in html and "kewirên" in html
    done = decide(client, second, "correct")
    html = done.get_data(as_text=True)
    assert "Lîste qediya, spas!" in html and "1 rast hatin nîşankirin" in html and "1 hatin derbaskirin" in html


def test_endless_list_does_not_bring_back_a_skipped_word(client, fake_wiki, app, monkeypatch):
    from imla import views
    monkeypatch.setattr(views, "BATCH", 1)
    first = login_and_start(client, size=0)
    second = decide(client, first, "skip")
    third = decide(client, second, "skip")
    assert "Lîste qediya, spas!" in third.get_data(as_text=True)


def test_start_screen_offers_an_endless_list(client):
    client.get("/login")
    html = client.get("/").get_data(as_text=True)
    assert 'value="0"' in html and "Bêsînor" in html and 'value="30"' not in html


def test_start_screen_shows_the_header_and_three_picture_steps(client):
    html = client.get("/").get_data(as_text=True)
    assert 'class="logo"' in html and ">Î<" not in html
    assert "Wîkîpediyaya kurdî," in html and "bê xeta îmlayê." in html
    assert 'class="wrong">kitab<' in html and "kitêb" in html and "kitêban" in html
    assert html.count('<span class="ico') == 3
    assert all(name in html for name in ("Bibîne", "Rast bike", "Qeyd bike"))
    assert "<strong>2</strong> li bendê" in html and "li <strong>1</strong> rûpelê" in html


def test_signed_in_home_keeps_the_numbers_but_not_the_steps(client):
    client.get("/login")
    html = client.get("/").get_data(as_text=True)
    assert "<strong>2</strong> li bendê" in html and 'class="steps"' not in html and "bê xeta îmlayê" not in html
    assert 'class="example"' not in html


def test_favicon_is_served_from_the_tool(client):
    html = client.get("/").get_data(as_text=True)
    assert 'rel="icon" href="/static/favicon.svg"' in html
    response = client.get("/static/favicon.svg")
    assert response.status_code == 200 and response.mimetype == "image/svg+xml"


def test_done_screen_says_one_page_in_the_singular(client, fake_wiki, app):
    first = login_and_start(client)
    second = decide(client, first, "change", instead="dûr")
    saved = review(client, decide(client, second, "change", instead="kevirên"))
    done = client.post("/round/continue", data={"csrf": csrf(saved)}, follow_redirects=True)
    html = done.get_data(as_text=True)
    assert "Lîste qediya, spas!" in html and "li 1 rûpelê" in html and "li 1 rûpelan" not in html
