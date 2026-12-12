"""Settings read from the environment (Toolforge: toolforge envvars); no secrets live in the repository."""
from __future__ import annotations

import os
from pathlib import Path


def _bool(name: str, default: bool = False) -> bool:
    return os.environ.get(name, str(default)).strip().lower() in ("1", "true", "yes", "on")


def load() -> dict:
    instance = Path(os.environ.get("IMLA_INSTANCE_DIR", Path(__file__).resolve().parent.parent / "instance"))
    return dict(
        SECRET_KEY=os.environ.get("IMLA_SECRET_KEY", ""),
        DATABASE_URL=os.environ.get("IMLA_DATABASE_URL", f"sqlite:///{instance / 'imla.sqlite'}"),
        WIKI_API=os.environ.get("IMLA_WIKI_API", "https://ku.wikipedia.org/w/api.php"),
        WIKI_URL=os.environ.get("IMLA_WIKI_URL", "https://ku.wikipedia.org"),
        # Consumer registered on Meta-Wiki (Special:OAuthConsumerRegistration), OAuth 1.0a.
        OAUTH_MWURI=os.environ.get("IMLA_OAUTH_MWURI", "https://meta.wikimedia.org/w/index.php"),
        OAUTH_KEY=os.environ.get("IMLA_OAUTH_KEY", ""),
        OAUTH_SECRET=os.environ.get("IMLA_OAUTH_SECRET", ""),
        USER_AGENT=os.environ.get("IMLA_USER_AGENT", "KontrolaImlaye/0.1 (https://kontrola-imlaye.toolforge.org/)"),
        # Change tag added to edits; it must exist on the wiki (Special:Tags) first.
        EDIT_TAG=os.environ.get("IMLA_EDIT_TAG", ""),
        LANG=os.environ.get("IMLA_LANG", "ku"),
        # 2: only sure findings; 1: also one-letter fixes.
        MIN_CONFIDENCE=int(os.environ.get("IMLA_MIN_CONFIDENCE", "2")),
        # Findings a reader sees per day with Weqf translations; after that they show without them.
        TRANSLATION_LIMIT=int(os.environ.get("IMLA_TRANSLATION_LIMIT", "300")),
        CHECKER_CMD=os.environ.get("IMLA_CHECKER_CMD", ""),
        # Local development: sign in without OAuth and never write to the wiki.
        DEV_LOGIN=_bool("IMLA_DEV_LOGIN"),
        DRY_RUN=_bool("IMLA_DRY_RUN"),
        SESSION_COOKIE_SECURE=_bool("IMLA_SECURE_COOKIES", True),
        SESSION_COOKIE_HTTPONLY=True,
        SESSION_COOKIE_SAMESITE="Lax",
        INSTANCE_DIR=str(instance),
    )
