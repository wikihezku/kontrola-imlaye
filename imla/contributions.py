"""An editor's own contributions: stored per day under a keyed hash, or in the session in a dry run."""
from __future__ import annotations

import hashlib
import hmac
from datetime import date, timedelta

from flask import current_app, session

from .db import COUNTS, now


def reader() -> str:
    """A keyed hash of the signed-in name, so no table holds user names."""
    name = session.get("user", "").encode("utf-8")
    return hmac.new(current_app.config["SECRET_KEY"].encode("utf-8"), name, hashlib.sha256).hexdigest()


def record(**counts: int) -> None:
    if not session.get("user") or not any(counts.values()):
        return
    if current_app.config["DRY_RUN"]:
        # A dry run writes nothing to the database; the counts live in the session until sign-out.
        days = session.setdefault("trial_activity", {})
        day = days.setdefault(now().date().isoformat(), dict.fromkeys(COUNTS, 0))
        for key, value in counts.items():
            day[key] += value
        session.modified = True
        return
    from . import store
    store().add_activity(reader(), **counts)


def by_day() -> dict[date, dict]:
    if current_app.config["DRY_RUN"]:
        return {date.fromisoformat(k): v for k, v in session.get("trial_activity", {}).items()}
    from . import store
    return store().activity_by_day(reader())


def summary(days: dict[date, dict], today: date | None = None) -> dict:
    """Totals, today, the last 7 days and the run of active days that ends today or yesterday."""
    today = today or now().date()
    total = {k: sum(d[k] for d in days.values()) for k in COUNTS}
    week_start = today - timedelta(days=6)
    week = {k: sum(d[k] for day, d in days.items() if day >= week_start) for k in COUNTS}
    active = {day for day, d in days.items() if any(d.values())}
    streak, day = 0, today if today in active else today - timedelta(days=1)
    while day in active:
        streak += 1
        day -= timedelta(days=1)
    last7 = [dict(day=week_start + timedelta(days=i), fixed=days.get(week_start + timedelta(days=i), {}).get("fixed", 0))
             for i in range(7)]
    top = max([d["fixed"] for d in last7] + [1])
    for d in last7:
        d["height"] = round(d["fixed"] * 100 / top)
    return dict(total=total, today=days.get(today, dict.fromkeys(COUNTS, 0)), week=week, streak=streak, last7=last7,
                any=any(total.values()))
