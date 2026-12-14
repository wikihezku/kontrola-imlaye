from datetime import date

from imla.contributions import summary


def day(fixed=0, pages=0, correct=0, skipped=0):
    return dict(fixed=fixed, pages=pages, correct=correct, skipped=skipped)


def test_summary_counts_totals_week_and_streak():
    today = date(2026, 12, 14)
    days = {date(2026, 12, 1): day(5, 2), date(2026, 12, 12): day(3, 1), date(2026, 12, 13): day(skipped=2),
            date(2026, 12, 14): day(4, 1, correct=1)}
    s = summary(days, today)
    assert s["total"]["fixed"] == 12 and s["total"]["pages"] == 4
    assert s["week"]["fixed"] == 7 and s["today"]["fixed"] == 4
    assert s["streak"] == 3
    assert [d["fixed"] for d in s["last7"]] == [0, 0, 0, 0, 3, 0, 4] and s["last7"][-1]["height"] == 100


def test_streak_still_counts_when_today_is_empty():
    s = summary({date(2026, 12, 13): day(1, 1)}, date(2026, 12, 14))
    assert s["streak"] == 1 and s["any"]


def test_summary_of_nothing():
    s = summary({}, date(2026, 12, 14))
    assert not s["any"] and s["streak"] == 0
