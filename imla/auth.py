"""Sign-in with the user's Wikimedia account through OAuth 1.0a (mwoauth)."""
from __future__ import annotations

import logging

import mwoauth
from flask import Blueprint, current_app, flash, redirect, request, session, url_for
from requests_oauthlib import OAuth1

from .i18n import strings

bp = Blueprint("auth", __name__)
log = logging.getLogger(__name__)


def _handshaker() -> mwoauth.Handshaker:
    cfg = current_app.config
    consumer = mwoauth.ConsumerToken(cfg["OAUTH_KEY"], cfg["OAUTH_SECRET"])
    return mwoauth.Handshaker(cfg["OAUTH_MWURI"], consumer, user_agent=cfg["USER_AGENT"])


def oauth() -> OAuth1 | None:
    """Request signer for the signed-in user, or None (development sign-in)."""
    token = session.get("access_token")
    if not token:
        return None
    cfg = current_app.config
    return OAuth1(cfg["OAUTH_KEY"], cfg["OAUTH_SECRET"], token[0], token[1])


@bp.route("/login")
def login():
    if current_app.config["DEV_LOGIN"]:
        session["user"] = request.args.get("name", "Ceribandin")
        return redirect(url_for("views.start"))
    redirect_url, request_token = _handshaker().initiate()
    session["request_token"] = [request_token.key, request_token.secret]
    return redirect(redirect_url)


@bp.route("/oauth-callback")
def callback():
    stored = session.pop("request_token", None)
    if not stored:
        return redirect(url_for("views.start"))
    try:
        handshaker = _handshaker()
        access = handshaker.complete(mwoauth.RequestToken(*stored), request.query_string)
        identity = handshaker.identify(access)
    except Exception:
        log.exception("OAuth sign-in failed")
        flash(strings(current_app.config["LANG"])["sign_in_failed"])
        return redirect(url_for("views.start"))
    session["access_token"] = [access.key, access.secret]
    session["user"] = identity["username"]
    return redirect(url_for("views.start"))


@bp.route("/logout", methods=["POST"])
def logout():
    session.clear()
    return redirect(url_for("views.start"))
