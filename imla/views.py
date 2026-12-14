"""The mobile screens: start, one finding at a time, saving a page, the end of a round."""
from __future__ import annotations

import logging
import secrets
from urllib.parse import quote

from flask import Blueprint, current_app, make_response, redirect, render_template, request, session, url_for

from . import contributions, fixes, i18n, store
from .auth import oauth
from .mediawiki import ApiError, EditConflict, Wiki

bp = Blueprint("views", __name__)
log = logging.getLogger(__name__)

# 0 is the list without an end: findings come in batches of BATCH until the editor stops.
SIZES = (10, 20, 0)
BATCH = 30
SEEN_LIMIT = 200
THEME_COOKIE = "imla_theme"


def wiki() -> Wiki:
    cfg = current_app.config
    return Wiki(cfg["WIKI_API"], cfg["USER_AGENT"], oauth())


def article_url(title: str) -> str:
    return f"{current_app.config['WIKI_URL']}/wiki/{quote(title.replace(' ', '_'))}"


def current_round() -> dict | None:
    return session.get("round")


def save_round(state: dict) -> None:
    session["round"] = state
    session.modified = True


def _unfinished(state: dict | None) -> bool:
    return bool(state) and (bool(state.get("save")) or bool(state.get("review")) or state["idx"] < len(state["ids"]))


@bp.route("/")
def start():
    cfg = current_app.config
    # A signed-in editor with a round under way goes straight back to it.
    if session.get("user") and _unfinished(current_round()):
        return redirect(url_for("views.finding"))
    s = store()
    mine = contributions.summary(contributions.by_day()) if session.get("user") else None
    return render_template(
        "start.html", sizes=SIZES, size=session.get("size", SIZES[0]),
        open_count=s.open_count(cfg["MIN_CONFIDENCE"]),
        page_count=s.open_page_count(cfg["MIN_CONFIDENCE"]), mine=mine,
    )


@bp.route("/theme", methods=["POST"])
def theme():
    """Sets the light or dark colours; the script does the same without reloading."""
    choice = request.form.get("theme")
    back = request.form.get("next", "")
    response = make_response(redirect(back if back.startswith("/") and not back.startswith("//") else url_for("views.start")))
    if choice in ("light", "dark"):
        response.set_cookie(THEME_COOKIE, choice, max_age=365 * 24 * 3600, samesite="Lax",
                            secure=current_app.config["SESSION_COOKIE_SECURE"])
    return response


@bp.route("/round", methods=["POST"])
def new_round():
    if not session.get("user"):
        return redirect(url_for("views.start"))
    old = current_round()
    if old:
        store().release(old["token"])
    size = request.form.get("size", type=int)
    size = size if size in SIZES else SIZES[0]
    session["size"] = size
    token = secrets.token_hex(16)
    ids = _claim_current(token, size or BATCH)
    save_round(dict(token=token, ids=ids, idx=0, outcomes={}, choices={}, saved=[], save=None, translated=[],
                    endless=size == 0, tally=dict(fixed=0, pages=0, correct=0, skipped=0, words=0), seen=[]))
    return redirect(url_for("views.finding"))


def _claim_current(token: str, size: int, seen: list[int] | None = None) -> list[int]:
    """Claims findings and keeps those whose word is still in the page's current text; the others become stale."""
    s = store()
    kept: list[int] = []
    tried: list[int] = []
    seen = list(seen or [])
    for _ in range(3):
        ids = s.claim(token, size - len(kept), current_app.config["MIN_CONFIDENCE"], exclude=tried + seen)
        if not ids:
            break
        tried += ids
        items = s.findings_by_id(ids)
        current = {}
        page_ids = sorted({f["page_id"] for f in items})
        try:
            for i in range(0, len(page_ids), 50):
                for page in wiki().pages(pageids=page_ids[i:i + 50]):
                    current[page.page_id] = page.text
        except (ApiError, OSError) as error:
            log.warning("could not read current pages: %s", error)
            return kept + ids
        stale = []
        for f in items:
            text = current.get(f["page_id"])
            try:
                if text is None:
                    raise fixes.FixNotFound(f["word"])
                fixes.locate(text, fixes.Fix(f["start"], f["length"], f["raw"], "", f["raw_before"], f["raw_after"]))
                kept.append(f["id"])
            except fixes.FixNotFound:
                stale.append(f["id"])
        if stale:
            s.mark(stale, "stale")
        if len(kept) >= size:
            break
    # Keep each page's findings together, in the order the claim gave.
    order = {i: n for n, i in enumerate(tried)}
    return sorted(kept, key=order.get)


@bp.route("/round")
def finding():
    state = current_round()
    if not state:
        return redirect(url_for("views.start"))
    if state.get("review"):
        return redirect(url_for("views.review"))
    if state.get("save"):
        return redirect(url_for("views.saved"))
    while state["idx"] < len(state["ids"]) or (state.get("endless") and _next_batch(state)):
        item = store().finding(state["ids"][state["idx"]])
        # Another round may have taken it after this one's claim ran out.
        if item and item["status"] == "open" and item["claimed_by"] == state["token"]:
            limited = not _translations_allowed(state, item)
            if limited:
                for suggestion in item["suggestions"]:
                    suggestion.pop("translations", None)
            save_round(state)
            done_before = state.get("tally", {}).get("words", 0)
            return render_template("finding.html", f=item, total=len(state["ids"]), current=state["idx"] + 1,
                                   endless=state.get("endless"), count=done_before + state["idx"] + 1,
                                   article=article_url(item["title"]), limited=limited)
        state["idx"] += 1
    save_round(state)
    return redirect(url_for("views.done"))


def _batch_stats(state: dict) -> dict:
    outcomes = list(state["outcomes"].values())
    saved_ids = [i for i in state["ids"] if state["outcomes"].get(str(i)) == "change"]
    saved_pages = set(state["saved"])
    fixed = sum(1 for f in store().findings_by_id(saved_ids) if f["page_id"] in saved_pages)
    return dict(fixed=fixed, pages=len(saved_pages), correct=outcomes.count("correct"), skipped=outcomes.count("skip"),
                words=state["idx"])


def _next_batch(state: dict) -> bool:
    """Endless list: adds this batch to the tally and claims the next one; False when nothing is left."""
    if state["idx"] < len(state["ids"]) or state.get("review") or state.get("save"):
        return False
    tally = state.setdefault("tally", dict(fixed=0, pages=0, correct=0, skipped=0, words=0))
    for key, value in _batch_stats(state).items():
        tally[key] += value
    # Words already shown are left out, so skipped or unsaved ones don't come straight back.
    state["seen"] = (state.get("seen", []) + state["ids"])[-SEEN_LIMIT:]
    store().release(state["token"])
    ids = _claim_current(state["token"], BATCH, state["seen"])
    state.update(ids=ids, idx=0, outcomes={}, choices={}, saved=[], translated=[])
    return bool(ids)


@bp.route("/round/decide", methods=["POST"])
def decide():
    state = current_round()
    if not state or state["idx"] >= len(state["ids"]):
        return redirect(url_for("views.finding"))
    finding_id = state["ids"][state["idx"]]
    if request.form.get("id", type=int) != finding_id:
        return redirect(url_for("views.finding"))
    item = store().finding(finding_id)
    action = request.form.get("action")
    value = _chosen(item, request.form.get("instead", ""), request.form.get("pick", ""))
    if action == "change" and value and value != item["word"]:
        outcome = "change"
        state["choices"][str(finding_id)] = value
    elif action == "correct":
        outcome = "correct"
    else:
        outcome = "skip"
    state["outcomes"][str(finding_id)] = outcome
    # A dry run keeps decisions in the round only, so trial clicks change nothing in the database.
    if not current_app.config["DRY_RUN"]:
        store().decide(item, outcome, value if outcome == "change" else None)
    contributions.record(correct=int(outcome == "correct"), skipped=int(outcome == "skip"))
    state["idx"] += 1
    page_id = item["page_id"]
    if _page_finished(state, page_id) and _changes(state, page_id):
        # Nothing goes to the wiki until the editor has looked at the page's changes and chosen to save them.
        state["review"] = page_id
    save_round(state)
    return redirect(url_for("views.finding"))


def _translations_allowed(state: dict, item: dict) -> bool:
    """Counts a finding with Weqf translations once per round against the reader's daily limit."""
    if not any(s.get("translations") for s in item["suggestions"]):
        return True
    translated = state.setdefault("translated", [])
    if item["id"] in translated:
        return True
    if not store().allow_lookup(contributions.reader(), current_app.config["TRANSLATION_LIMIT"]):
        return False
    translated.append(item["id"])
    return True


def _chosen(item: dict, typed: str, picked: str) -> str:
    """The typed word, unless the box still holds the first suggestion and another was picked (no JavaScript)."""
    typed, picked = typed.strip(), picked.strip()
    first = item["suggestions"][0]["word"] if item["suggestions"] else item["word"]
    if picked and typed == first:
        return picked
    return typed or picked


def _page_finished(state: dict, page_id: int) -> bool:
    if state["idx"] >= len(state["ids"]):
        return True
    following = store().finding(state["ids"][state["idx"]])
    return following is None or following["page_id"] != page_id


def _changes(state: dict, page_id: int) -> list[dict]:
    ids = [i for i in state["ids"] if state["outcomes"].get(str(i)) == "change"]
    return [f for f in store().findings_by_id(ids) if f["page_id"] == page_id]


def _save_page(state: dict, page_id: int) -> None:
    """Applies the round's changes to the page's current text and saves it; the result goes to state['save']."""
    cfg = current_app.config
    t = i18n.strings(cfg["LANG"])
    items = _changes(state, page_id)
    planned = [fixes.Fix(f["start"], f["length"], f["raw"], state["choices"][str(f["id"])], f["raw_before"], f["raw_after"])
               for f in items]
    ids = [f["id"] for f in items]
    title = items[0]["title"]
    result = dict(page_id=page_id, title=title, ok=False, error=None, revid=None,
                  changes=[dict(wrong=f["word"], right=state["choices"][str(f["id"])]) for f in items],
                  summary=t["summary_text"].format(n=len(items)), dry_run=cfg["DRY_RUN"])
    try:
        client = wiki()
        page = client.page(page_id)
        if page is None:
            raise EditConflict("missing")
        text = fixes.apply(page.text, planned)
        if cfg["DRY_RUN"]:
            log.info("dry run: would save %s with %d changes", title, len(items))
            store().release(state["token"], ids)
            store().mark(ids, "open", "dry-run")
        else:
            result["revid"] = client.edit(page, text, result["summary"], cfg["EDIT_TAG"])
            store().mark(ids, "fixed", "fixed")
        result["ok"] = True
        state["saved"].append(page_id)
        contributions.record(fixed=len(items), pages=1)
    except (fixes.FixNotFound, EditConflict):
        result["error"] = "changed"
    except (ApiError, OSError) as error:
        log.warning("saving %s failed: %s", title, error)
        result["error"] = "failed"
    state["save"] = result


@bp.route("/round/review")
def review():
    state = current_round()
    if not state or not state.get("review"):
        return redirect(url_for("views.finding"))
    items = _changes(state, state["review"])
    changes = [dict(wrong=f["word"], right=state["choices"][str(f["id"])], before=f["before"], after=f["after"]) for f in items]
    return render_template("review.html", title=items[0]["title"] if items else "", changes=changes,
                           article=article_url(items[0]["title"]) if items else "")


@bp.route("/round/review", methods=["POST"])
def review_decide():
    state = current_round()
    if not state or not state.get("review"):
        return redirect(url_for("views.finding"))
    page_id = state["review"]
    state["review"] = None
    if request.form.get("action") == "save":
        _save_page(state, page_id)
        save_round(state)
        return redirect(url_for("views.saved"))
    _unsave(state, page_id)
    save_round(state)
    return redirect(url_for("views.finding"))


def _unsave(state: dict, page_id: int) -> None:
    """Leaves the page as it is on the wiki; its findings go back to the list."""
    page_items = _changes(state, page_id)
    ids = [f["id"] for f in page_items]
    store().release(state["token"], ids)
    store().mark(ids, "open", "not-saved")
    for i in ids:
        state["outcomes"][str(i)] = "not-saved"


@bp.route("/round/saved")
def saved():
    state = current_round()
    if not state or not state.get("save"):
        return redirect(url_for("views.finding"))
    result = state["save"]
    diff = f"{current_app.config['WIKI_URL']}/w/index.php?diff={result['revid']}" if result.get("revid") else None
    template = "saved.html" if result["ok"] else "error.html"
    return render_template(template, r=result, diff=diff,
                           last_scan=i18n.date(store().last_scan(), current_app.config["LANG"]))


@bp.route("/round/continue", methods=["POST"])
def after_save():
    state = current_round()
    if state:
        if state.get("save") and not state["save"]["ok"]:
            # Skipping the page: its changes stay unsaved and its findings go back to the list.
            _unsave(state, state["save"]["page_id"])
        state["save"] = None
        save_round(state)
    return redirect(url_for("views.finding"))


@bp.route("/round/retry", methods=["POST"])
def retry():
    state = current_round()
    if state and state.get("save"):
        _save_page(state, state["save"]["page_id"])
        save_round(state)
    return redirect(url_for("views.saved"))


@bp.route("/round/end", methods=["POST"])
def end_round():
    state = current_round()
    if state:
        remaining = state["ids"][state["idx"]:]
        store().release(state["token"], remaining)
        # Words already changed on the page in hand are offered for review, not dropped.
        pending = None
        if state["idx"] and not state.get("save") and not state.get("review"):
            last = store().finding(state["ids"][state["idx"] - 1])
            if last and last["page_id"] not in state["saved"] and _changes(state, last["page_id"]):
                pending = last["page_id"]
        state["idx"] = len(state["ids"])
        state["save"] = None
        if pending is not None:
            state["review"] = pending
        save_round(state)
        if state.get("review"):
            return redirect(url_for("views.review"))
    return redirect(url_for("views.done"))


@bp.route("/round/done")
def done():
    state = current_round()
    if not state:
        return redirect(url_for("views.start"))
    stats = _batch_stats(state)
    for key, value in state.get("tally", {}).items():
        stats[key] += value
    return render_template("done.html", stats=stats, mine=contributions.summary(contributions.by_day()))


@bp.route("/home", methods=["POST"])
def home():
    state = session.pop("round", None)
    if state:
        store().release(state["token"])
    return redirect(url_for("views.start"))
