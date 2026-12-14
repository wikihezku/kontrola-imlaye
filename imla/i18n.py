"""Interface text by language; Kurmancî first, Soranî (ckb, rtl) and English can be added as new keys."""
from __future__ import annotations

STRINGS = {
    "ku": {
        "dir": "ltr",
        "app_name": "Kontrola Îmlayê",
        "app_subtitle": "Rastkirina xetayên îmlayê li Wîkîpediyayê",
        "tagline": "Xetayên îmlayê yên Wîkîpediyaya kurdî ji telefona xwe rast bike.",
        "how_1": "Meqaleyên Wîkîpediyayê ji bo xetayên îmlayê tên kontrolkirin.",
        "how_2": "Tu kelîmeyên xelet yek bi yek dibînî û qerara xwe didî.",
        "how_3": "Rastkirinên te bi hesabê te li ser Wîkîpediyayê tên qeydkirin.",
        "sign_in": "Bi hesabê Wîkîpediyayê têkeve",
        "sign_in_note": "Guhartin bi navê te û bi nîşana Kontrola Îmlayê tên qeydkirin.",
        "sign_in_failed": "Têketin pêk nehat. Dîsa biceribîne.",
        "sign_in_trial": "Bê hesab biceribîne",
        "sign_in_trial_note": "Guhertoya ceribandinê: tu guhartin naçe Wîkîpediyayê û tiştek nayê qeydkirin.",
        "account": "Hesab",
        "sign_out": "Derkeve",
        "tile_open": "kelîme li benda rastkirinê",
        "tile_scan": "kontrola dawî",
        "demo_label": "Mîsal",
        "demo_before": "Min ev",
        "demo_wrong": "kitab",
        "demo_right": "kitêb",
        "demo_after": "xwend.",
        "demo_sr": "Mîsal: kelîmeya «{wrong}» dibe «{right}».",
        "nothing_open": "Niha kelîmeyek ji bo rastkirinê nîne. Piştî kontrola din dîsa were.",
        "round_size": "Di lîsteyekê de çend kelîme?",
        "start": "Dest pê bike",
        "unlimited": "Bêsînor",
        "end_round": "Lîsteyê biqedîne",
        "progress": "Rewşa lîsteyê",
        "article": "Meqale",
        "open_article": "Meqaleyê veke",
        "not_in_dict": "Ne di ferhengê de",
        "instead": "Biguhêre bi",
        "suggestion": "Tewsiye",
        "form_of": "Formeke {lemma}",
        "source": "Wîkîferheng",
        "weqf": "Weqfa Mezopotamyayê",
        "open_entry": "Di ferhengê de veke",
        "turkish": "Tirkî",
        "english": "Îngilîzî",
        "persian": "Farisî",
        "translations_limit": "Tercumeyên Weqfê ji bo îro qediyan; sibê dîsa tên nîşandan.",
        "change": "Biguhêre",
        "skip": "Derbas bike",
        "is_correct": "Ev kelîme rast e",
        "is_correct_short": "Rast e",
        "review_title": "Guhartinên vê rûpelê",
        "review_note": "Hîn tiştek nehatiye qeydkirin. «Qeyd bike» van rastkirinan wekî guhartinek bi navê te li Wîkîpediyayê qeyd dike.",
        "review_note_trial": "Guhertoya ceribandinê: «Qeyd bike» jî tiştekî naşîne Wîkîpediyayê.",
        "save_page": "Qeyd bike",
        "discard_page": "Qeyd neke",
        "discard_note": "«Qeyd neke» rûpelê wekî xwe dihêle û van kelîmeyan dîsa dixe lîsteyê.",
        "saved": "Hat qeydkirin",
        "dry_run": "Ceribandin: guhartin ne hat qeydkirin",
        "page": "Rûpel",
        "saving_note": "Berî qeydkirinê rûpela niha ya li ser Wîkîpediyayê dîsa hat kontrolkirin, da ku guhartinên kesên din winda nebin.",
        "step_1": "Rûpela niha hat xwendin",
        "step_2": "Rastkirin li rûpelê hatin bicîhkirin",
        "step_3": "Guhartin hat qeydkirin",
        "summary_label": "Kurteya guhartinê",
        "summary_text": "Rastkirina îmlayê: {n} kelîme (Kontrola Îmlayê)",
        "changes_label": "Rastkirin",
        "continue": "Dewam bike",
        "view_edit": "Guhartinê bibîne",
        "done_title": "Lîste qediya, spas!",
        "stat_fixed": "kelîme hatin rastkirin",
        "stat_skipped": "hatin derbaskirin",
        "stat_correct": "rast hatin nîşankirin",
        "stat_pages": "rûpel hatin guhartin",
        "log_note": "Qerarên te bêyî navê te tên qeydkirin, da ku tewsiye baştir bibin.",
        "new_round": "Lîsteyeke din",
        "see_edits": "Guhartinên xwe bibîne",
        "home": "Vegere destpêkê",
        "err_title": "Rûpel piştî kontrolê hatiye guhartin",
        "err_body": "Kesekî din ev rûpel guhartiye, loma rastkirinên te yên li vê rûpelê hîn nehatin qeydkirin.",
        "err_failed_title": "Qeydkirin pêk nehat",
        "err_failed_body": "Wîkîpediyayê guhartin qebûl nekir. Dîsa biceribîne an vê rûpelê derbas bike.",
        "last_scan": "Kontrola dawî: {date}",
        "retry": "Rûpelê dîsa kontrol bike",
        "skip_page": "Vê rûpelê derbas bike",
        "theme_dark": "Rengê tarî",
        "theme_light": "Rengê ronî",
        "contributions": "Beşdariyên te",
        "words_fixed": "kelîme hatin rastkirin",
        "pages_edited": "rûpel",
        "today": "îro",
        "this_week": "vê hefteyê",
        "streak": "roj li pey hev",
        "no_contributions": "Hîn kelîmeyek rast nekiriye. Bi lîsteya xwe ya yekem dest pê bike.",
        "trial_contributions": "Di ceribandinê de ev hejmar tenê heta derketinê dimînin.",
        "last_7_days": "7 rojên dawî",
        "round_fixed": "kelîme di vê lîsteyê de hatin rastkirin",
        "round_correct": "{n} rast hatin nîşankirin",
        "round_skipped": "{n} hatin derbaskirin",
        "round_pages": "li {n} rûpelan",
        "total_so_far": "Bi tevahî: {words} kelîme li {pages} rûpelan",
        "months": "Kanûna Paşîn|Sibat|Adar|Nîsan|Gulan|Hezîran|Tîrmeh|Tebax|Îlon|Çiriya Pêşîn|Çiriya Paşîn|Kanûna Pêşîn",
    },
}

DEFAULT = "ku"


def strings(lang: str) -> dict:
    return STRINGS.get(lang, STRINGS[DEFAULT])


def number(n: int) -> str:
    """Thousands separated by spaces (1 240)."""
    return f"{n:,}".replace(",", " ")


def date(value, lang: str) -> str:
    if value is None:
        return ""
    months = strings(lang)["months"].split("|")
    return f"{value.day}ê {months[value.month - 1]}"
