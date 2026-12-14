"""Kontrola Îmlayê: fix spelling mistakes on Kurdish Wikipedia, one word at a time, from a phone."""
from __future__ import annotations

import logging
import secrets
from pathlib import Path

from flask import Flask, abort, request, session

from . import config, i18n
from .db import Store


def create_app(overrides: dict | None = None) -> Flask:
    app = Flask(__name__)
    app.config.update(config.load())
    app.config.update(overrides or {})
    if not app.config["SECRET_KEY"]:
        if not app.config["DEV_LOGIN"]:
            raise RuntimeError("IMLA_SECRET_KEY is not set")
        app.config["SECRET_KEY"] = secrets.token_hex(32)
    if app.config["DATABASE_URL"].startswith("sqlite:///"):
        Path(app.config["DATABASE_URL"][len("sqlite:///"):]).parent.mkdir(parents=True, exist_ok=True)

    app.extensions["imla.store"] = Store(app.config["DATABASE_URL"])
    app.extensions["imla.store"].create()

    from . import auth, cli, views
    app.register_blueprint(auth.bp)
    app.register_blueprint(views.bp)
    cli.register(app)

    @app.before_request
    def check_csrf() -> None:
        if request.method == "POST":
            sent = request.form.get("csrf")
            if not sent or not secrets.compare_digest(sent, session.get("csrf", "")):
                abort(400)

    @app.context_processor
    def template_globals() -> dict:
        if "csrf" not in session:
            session["csrf"] = secrets.token_urlsafe(24)
        lang = app.config["LANG"]
        theme = request.cookies.get("imla_theme")
        return dict(theme=theme if theme in ("light", "dark") else None, t=i18n.strings(lang), lang=lang, csrf=session["csrf"], number=i18n.number,
                    user=session.get("user"), wiki_url=app.config["WIKI_URL"],
                    dev_login=app.config["DEV_LOGIN"], dry_run=app.config["DRY_RUN"],
                    weqf_url="https://www.ferhengkurdi.com/?q=", wiktionary_url="https://ku.wiktionary.org/wiki/")

    logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(name)s: %(message)s")
    return app


def store() -> Store:
    from flask import current_app
    return current_app.extensions["imla.store"]
