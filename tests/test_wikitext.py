from imla.wikitext import JOIN, mask


def test_same_length_and_prose_kept():
    text = "{{Agahîdank|nav=x}}\nEw li [[Dîcle|çemê Dîclê]] dijî.<ref>Çavkanî</ref>"
    m = mask(text)
    assert len(m.text) == len(text)
    assert "Ew li" in m.text and "çemê Dîclê" in m.text
    assert "Agahîdank" not in m.text and "Çavkanî" not in m.text and "Dîcle|" not in m.text


def test_bold_marks_join_a_word():
    m = mask("Li '''zozan'''en bilind.")
    assert m.text.replace(JOIN, "") == "Li zozanen bilind."
    start = m.text.index("zozan")
    assert m.is_clean(start, 5)
    assert not m.is_clean(start, 13)


def test_links_without_text_files_and_categories_are_not_prose():
    m = mask("[[Kurdistan]]ê [[Wêne:a.jpg|thumb|wêneyek]] [[Kategorî:Bajar]]")
    assert "Kurdistan" not in m.text and "wêneyek" not in m.text and "Bajar" not in m.text


def test_headings_tables_and_external_link_titles_are_prose():
    m = mask("== Dîrok ==\n{|\n| style=\"a\" | hucre\n|}\n[https://x.org malpera wan]")
    assert "Dîrok" in m.text and "hucre" in m.text and "malpera wan" in m.text
    assert "style" not in m.text and "x.org" not in m.text


def test_italics_are_marked():
    text = "Navê wê ''Homo sapiens'' e."
    m = mask(text)
    assert m.in_italic(text.index("Homo"), 4)
    assert not m.in_italic(text.index("Navê"), 4)


def test_quotes_and_comments_are_skipped():
    m = mask("Wî got: <blockquote>Gotina kevn</blockquote> <!-- not --> û çû.")
    assert "Gotina" not in m.text and "not" not in m.text and "û çû." in m.text


def test_readable_drops_markup():
    text = "Li '''zozan'''en bilind."
    m = mask(text)
    assert m.readable(0, len(text)) == "Li zozanen bilind."


def test_link_trail_is_marked():
    text = "ji [[Roma]]yiyan mane"
    m = mask(text)
    assert m.touches_link(text.index("yiyan"), 5)
    assert not m.touches_link(text.index("mane"), 4)
