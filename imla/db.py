"""Storage for scanned pages, findings and the anonymous decision log (SQLite locally, ToolsDB on Toolforge)."""
from __future__ import annotations

import json
from datetime import datetime, timedelta, timezone

from sqlalchemy import (
    Boolean, Column, Date, DateTime, Integer, MetaData, String, Table, Text, and_, create_engine, delete, func,
    insert, or_, select, update,
)
from sqlalchemy.engine import Engine

metadata = MetaData()

pages = Table(
    "pages", metadata,
    Column("page_id", Integer, primary_key=True, autoincrement=False),
    Column("title", String(255), nullable=False),
    Column("revid", Integer, nullable=False),
    Column("scanned_at", DateTime, nullable=False),
    Column("score", Integer, nullable=False, default=0),
)

# confidence: 0 low, 1 medium, 2 high; status: open, fixed, correct, stale.
findings = Table(
    "findings", metadata,
    Column("id", Integer, primary_key=True),
    Column("page_id", Integer, nullable=False, index=True),
    Column("revid", Integer, nullable=False),
    Column("start", Integer, nullable=False),
    Column("length", Integer, nullable=False),
    Column("word", String(255), nullable=False),
    Column("raw", String(255), nullable=False),
    Column("sentence_start", Boolean, nullable=False, default=False),
    Column("suggestions", Text, nullable=False),
    Column("confidence", Integer, nullable=False, index=True),
    Column("reason", String(32), nullable=False),
    Column("before", Text, nullable=False),
    Column("after", Text, nullable=False),
    Column("raw_before", Text, nullable=False),
    Column("raw_after", Text, nullable=False),
    Column("status", String(16), nullable=False, default="open", index=True),
    Column("skips", Integer, nullable=False, default=0),
    Column("claimed_by", String(64), nullable=True, index=True),
    Column("claimed_until", DateTime, nullable=True),
)

# One row per decision, without the user's name.
decisions = Table(
    "decisions", metadata,
    Column("id", Integer, primary_key=True),
    Column("finding_id", Integer, nullable=False, index=True),
    Column("word", String(255), nullable=False),
    Column("offered", String(255), nullable=True),
    Column("replacement", String(255), nullable=True),
    Column("outcome", String(16), nullable=False),
    Column("confidence", Integer, nullable=False),
    Column("reason", String(32), nullable=False),
    Column("created_at", DateTime, nullable=False),
)

# Findings shown with Weqf translations per reader and day; the reader is a keyed hash, never a name.
lookups = Table(
    "lookups", metadata,
    Column("reader", String(64), primary_key=True),
    Column("day", Date, primary_key=True),
    Column("count", Integer, nullable=False, default=0),
)


# Each editor's counts per day under the same keyed hash, so the tool can show them their own contributions.
activity = Table(
    "activity", metadata,
    Column("reader", String(64), primary_key=True),
    Column("day", Date, primary_key=True),
    Column("fixed", Integer, nullable=False, default=0),
    Column("pages", Integer, nullable=False, default=0),
    Column("correct", Integer, nullable=False, default=0),
    Column("skipped", Integer, nullable=False, default=0),
)

COUNTS = ("fixed", "pages", "correct", "skipped")


def now() -> datetime:
    return datetime.now(timezone.utc).replace(tzinfo=None)


class Store:
    def __init__(self, url: str):
        self.engine: Engine = create_engine(url, pool_pre_ping=True, future=True)

    def create(self) -> None:
        metadata.create_all(self.engine)

    # Scanning

    def replace_page(self, page_id: int, title: str, revid: int, rows: list[dict]) -> int:
        """Stores a page's new findings; open ones from an older scan go, claimed ones stay with their round."""
        with self.engine.begin() as conn:
            kept = set(conn.execute(
                select(findings.c.word).where(findings.c.page_id == page_id, findings.c.status == "correct")
            ).scalars())
            conn.execute(delete(findings).where(
                findings.c.page_id == page_id, findings.c.status == "open",
                or_(findings.c.claimed_until.is_(None), findings.c.claimed_until < now()),
            ))
            rows = [r for r in rows if r["word"] not in kept]
            for row in rows:
                row.update(page_id=page_id, revid=revid, status="open", skips=0)
            if rows:
                conn.execute(insert(findings), rows)
            score = sum(1 for r in rows if r["confidence"] == 2)
            if conn.execute(select(pages.c.page_id).where(pages.c.page_id == page_id)).first():
                conn.execute(update(pages).where(pages.c.page_id == page_id).values(
                    title=title, revid=revid, scanned_at=now(), score=score))
            else:
                conn.execute(insert(pages).values(page_id=page_id, title=title, revid=revid, scanned_at=now(), score=score))
            return len(rows)

    # Rounds

    def open_count(self, min_confidence: int) -> int:
        with self.engine.connect() as conn:
            return conn.execute(select(func.count()).select_from(findings).where(
                findings.c.status == "open", findings.c.confidence >= min_confidence)).scalar_one()

    def open_page_count(self, min_confidence: int) -> int:
        with self.engine.connect() as conn:
            return conn.execute(select(func.count(func.distinct(findings.c.page_id))).where(
                findings.c.status == "open", findings.c.confidence >= min_confidence)).scalar_one()

    def last_scan(self) -> datetime | None:
        with self.engine.connect() as conn:
            return conn.execute(select(func.max(pages.c.scanned_at))).scalar()

    def claim(self, token: str, size: int, min_confidence: int, minutes: int = 30, max_skips: int = 3,
              exclude: list[int] | None = None) -> list[int]:
        """Claims up to size open findings, whole pages first, the pages with the most sure findings first."""
        until = now() + timedelta(minutes=minutes)
        free = or_(findings.c.claimed_until.is_(None), findings.c.claimed_until < now())
        with self.engine.begin() as conn:
            candidates = conn.execute(
                select(findings.c.id, findings.c.page_id)
                .join(pages, pages.c.page_id == findings.c.page_id)
                .where(findings.c.status == "open", findings.c.confidence >= min_confidence,
                       findings.c.skips < max_skips, free,
                       ~findings.c.id.in_(exclude or []))
                .order_by(pages.c.score.desc(), findings.c.page_id, findings.c.start)
                .limit(size * 3)
            ).all()
            claimed = []
            for finding_id, _ in candidates:
                if len(claimed) >= size:
                    break
                # Conditional update: another round may have claimed it a moment ago.
                result = conn.execute(update(findings).where(findings.c.id == finding_id, free)
                                      .values(claimed_by=token, claimed_until=until))
                if result.rowcount:
                    claimed.append(finding_id)
            return claimed

    def release(self, token: str, ids: list[int] | None = None) -> None:
        where = [findings.c.claimed_by == token]
        if ids is not None:
            where.append(findings.c.id.in_(ids))
        with self.engine.begin() as conn:
            conn.execute(update(findings).where(and_(*where)).values(claimed_by=None, claimed_until=None))

    def finding(self, finding_id: int) -> dict | None:
        with self.engine.connect() as conn:
            row = conn.execute(
                select(findings, pages.c.title).join(pages, pages.c.page_id == findings.c.page_id)
                .where(findings.c.id == finding_id)
            ).mappings().first()
        if row is None:
            return None
        result = dict(row)
        result["suggestions"] = json.loads(result["suggestions"])
        return result

    def findings_by_id(self, ids: list[int]) -> list[dict]:
        found = {f["id"]: f for f in (self.finding(i) for i in ids) if f}
        return [found[i] for i in ids if i in found]

    def decide(self, finding: dict, outcome: str, replacement: str | None = None) -> None:
        """Logs a decision; skip and correct also change the finding at once."""
        offered = finding["suggestions"][0]["word"] if finding["suggestions"] else None
        with self.engine.begin() as conn:
            conn.execute(insert(decisions).values(
                finding_id=finding["id"], word=finding["word"], offered=offered, replacement=replacement,
                outcome=outcome, confidence=finding["confidence"], reason=finding["reason"], created_at=now()))
            values = {}
            if outcome == "skip":
                values = dict(skips=findings.c.skips + 1, claimed_by=None, claimed_until=None)
            elif outcome == "correct":
                values = dict(status="correct", claimed_by=None, claimed_until=None)
            if values:
                conn.execute(update(findings).where(findings.c.id == finding["id"]).values(**values))

    def mark(self, ids: list[int], status: str, outcome: str | None = None) -> None:
        """Sets the status of findings after a save; logs the save's outcome."""
        with self.engine.begin() as conn:
            conn.execute(update(findings).where(findings.c.id.in_(ids))
                         .values(status=status, claimed_by=None, claimed_until=None))
            if outcome:
                for finding_id in ids:
                    conn.execute(update(decisions).where(decisions.c.finding_id == finding_id,
                                                         decisions.c.outcome == "change")
                                 .values(outcome=outcome))

    def allow_lookup(self, reader: str, limit: int) -> bool:
        """Counts one finding shown with translations; False once the reader reached today's limit."""
        today = now().date()
        with self.engine.begin() as conn:
            conn.execute(delete(lookups).where(lookups.c.day < today - timedelta(days=1)))
            count = conn.execute(select(lookups.c.count).where(lookups.c.reader == reader, lookups.c.day == today)).scalar()
            if count is None:
                conn.execute(insert(lookups).values(reader=reader, day=today, count=1))
                return True
            if count >= limit:
                return False
            conn.execute(update(lookups).where(lookups.c.reader == reader, lookups.c.day == today)
                         .values(count=lookups.c.count + 1))
            return True

    def add_activity(self, reader: str, **counts: int) -> None:
        """Adds to the reader's counts for today."""
        today = now().date()
        values = {k: counts.get(k, 0) for k in COUNTS}
        with self.engine.begin() as conn:
            where = and_(activity.c.reader == reader, activity.c.day == today)
            if conn.execute(select(activity.c.reader).where(where)).first():
                conn.execute(update(activity).where(where).values(**{k: activity.c[k] + v for k, v in values.items()}))
            else:
                conn.execute(insert(activity).values(reader=reader, day=today, **values))

    def activity_by_day(self, reader: str) -> dict:
        """The reader's counts by day, oldest first."""
        with self.engine.connect() as conn:
            rows = conn.execute(select(activity).where(activity.c.reader == reader).order_by(activity.c.day)).mappings()
            return {r["day"]: {k: r[k] for k in COUNTS} for r in rows}

    def stats(self) -> dict:
        with self.engine.connect() as conn:
            by_status = dict(conn.execute(select(findings.c.status, func.count()).group_by(findings.c.status)).all())
            by_outcome = dict(conn.execute(select(decisions.c.outcome, func.count()).group_by(decisions.c.outcome)).all())
            page_count = conn.execute(select(func.count()).select_from(pages)).scalar_one()
        return {"pages": page_count, "findings": by_status, "decisions": by_outcome}
