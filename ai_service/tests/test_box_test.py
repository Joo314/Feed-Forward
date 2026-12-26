import pytest

from tools.box_test import GROUPS, interval, summarize


def rows(accepted_good, accepted_bad=0):
    out = [{"group": "accept", "decision": "accept" if i < accepted_good else "review"} for i in range(GROUPS["accept"])]
    for g, n in GROUPS.items():
        if g != "accept":
            out += [{"group": g, "decision": "retake"} for _ in range(n)]
    for i in range(accepted_bad):
        out[-1 - i]["decision"] = "accept"
    return out


def test_interval_matches_the_protocol_example():
    low, high = interval(48, 50)
    assert (round(low, 2), round(high, 2)) == (0.87, 0.99)
    assert interval(0, 0) == (0.0, 1.0)


@pytest.mark.parametrize("good, bad, kind, ready", [
    (48, 0, "real", True), (44, 0, "real", False), (48, 1, "real", False), (50, 0, "synthetic", False)])
def test_ready_only_for_a_good_real_run(good, bad, kind, ready):
    s = summarize(rows(good, bad), kind)
    assert s["complete"] and s["ready"] is ready


def test_a_short_set_is_never_ready():
    assert summarize(rows(50)[:-1], "real")["ready"] is False
